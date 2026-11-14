#pragma once

// Fixed semantic reader, closed against the independent native-call oracle. No private function calls, object hooks or caller-supplied
// addresses: all reads start at one verified Viewer-owned Timeline widget.
namespace DecodedTimeline {

struct Failure { QString code; };
struct Layout {
    const char* hash;
    quintptr viewTable, modelTable, providerTable, metricRowTable, eventRowTable;
    quintptr samplerOffset, syncOffset, clockOffset;
    quintptr rangeFlagOffset, deviceIndexOffset;
    quint64 timingRecordStride;
    bool clipsEnd;
    quintptr metricRowsOffset, contextRowOffset;
    quint64 metricRowStride;
    quint32 contextKind;
};
static const Layout layouts[] = {
    {"79c8abbefc3c98026d5d49b2f0348adaa66cfd07df7b5be60047963dda24ece4",
     0xa48720, 0xa47848, 0x894438, 0xa49e70, 0xa49d18, 0x9f0, 0x970, 0x320, 0xbb8, 0x1d0, 0xa8, true, 0xc0, 0xf8, 32, 12},
    {"b4440c29315e92f4a0afa13ceb3505d4d7009e70b3fc9703b7e6b10396d1c422",
     0xa18688, 0xa18470, 0x8680f8, 0xa1b808, 0xa1adb0, 0x9c0, 0x940, 0x300, 0xb88, 0x1b0, 0x90, false, 0xb8, 0xe0, 32, 11},
};

class Reader {
public:
    Reader(QApplication* application) {
        const HMODULE module = GetModuleHandleW(L"WarpVizPlugin.dll");
        wchar_t path[32768]{};
        if (!module || !GetModuleFileNameW(module, path, 32768)) fail("not-loaded");
        QFile file(QString::fromWCharArray(path));
        if (!file.open(QIODevice::ReadOnly) || file.size() > 128 * 1024 * 1024) fail("module-unreadable");
        moduleHash = QCryptographicHash::hash(file.readAll(), QCryptographicHash::Sha256).toHex();
        for (const auto& entry : layouts) if (moduleHash == entry.hash) layout = &entry;
        if (!layout) fail("unsupported-ui-module");
        base = reinterpret_cast<quintptr>(module);
        QWidget* timelineWidget = nullptr;
        for (QWidget* widget : application->allWidgets()) {
            if (QString::fromLatin1(widget->metaObject()->className()) != "NV::UI::WarpScrubberView") continue;
            if (view) fail("ambiguous-timeline");
            view = reinterpret_cast<quintptr>(dynamic_cast<void*>(widget));
            timelineWidget = widget;
        }
        if (!view) fail("not-loaded");
        requireTable(view, layout->viewTable);
        for (QObject* object : timelineWidget->findChildren<QObject*>()) {
            if (QString::fromLatin1(object->metaObject()->className()) != "NV::UI::WarpScrubberModel") continue;
            if (model) fail("ambiguous-timeline-model");
            model = reinterpret_cast<quintptr>(dynamic_cast<void*>(object));
        }
        if (!model) fail("not-loaded");
        requireTable(model, layout->modelTable);
        provider = u64(model + 0x10) + 24;
        requireTable(provider, layout->providerTable);
        quintptr range = provider + layout->clockOffset;
        if (u8(provider + layout->rangeFlagOffset)) {
            const auto deviceIndex = u32(provider + layout->deviceIndexOffset);
            const auto timingIndex = u32(provider + layout->deviceIndexOffset + 4);
            if (deviceIndex >= 128 || timingIndex >= 10000) fail("not-loaded");
            const auto deviceArray = u64(provider + layout->deviceIndexOffset + 8);
            const auto device = u64(deviceArray + deviceIndex * 8);
            const auto timings = span(device + 0x68, layout->timingRecordStride, 10000);
            if (timingIndex >= timings.count) fail("not-loaded");
            const auto ranges = span(timings.begin + timingIndex * layout->timingRecordStride, 16, 10000);
            if (!ranges.count) fail("not-loaded");
            range = ranges.begin;
        }
        beginNs = u64(range);
        endNs = u64(range + 8);
        if (!beginNs || endNs <= beginNs) fail("not-loaded");
        if (endNs - beginNs > 3600000000000ULL) fail("capture-duration-limit");
    }

    QJsonObject clock() const {
        return {{"unit", "ns"}, {"originTimestamp", QString::number(beginNs)},
            {"endTimestamp", QString::number(endNs)}, {"duration", qint64(endNs - beginNs)},
            {"displayClipsEnd", layout->clipsEnd}};
    }
    QString scopeKey() const {
        const auto material = moduleHash + '|' + QByteArray::number(beginNs) + '|' + QByteArray::number(endNs);
        return "t" + QString::fromLatin1(QCryptographicHash::hash(material, QCryptographicHash::Sha256).toHex().left(16));
    }

    QJsonObject run(const QString& query, const QString& key, int offset, int limit) {
        if (offset < 0 || limit < 1 || limit > 10000) fail("invalid-page");
        QJsonObject output{{"schema", "NsightDecodedTimelineV1"}, {"query", query},
            {"scope", "wholeTrace"}, {"clock", clock()}, {"uiModuleSha256", QString::fromLatin1(moduleHash)}};
        if (query == "metrics" || query == "samples") {
            auto metrics = metricCatalog();
            if (query == "metrics") {
                QJsonArray items;
                for (const auto& metric : metrics) items.append(metric.json);
                output.insert("page", page(items, offset, limit));
            } else {
                const Metric* selected = nullptr;
                for (const auto& metric : metrics) if (metric.json.value("key").toString() == key) selected = &metric;
                if (!selected) fail("metric-not-found");
                output.insert("metric", selected->json);
                output.insert("page", samples(*selected, offset, limit));
            }
        } else if (query == "contexts") output.insert("page", page(contexts(), offset, limit));
        else if (query == "sync") output.insert("page", page(synchronization(), offset, limit));
        else fail("unknown-query");
        output.insert("status", "complete");
        return output;
    }

private:
    struct Span { quintptr begin; quint64 count; };
    struct Metric { QJsonObject json; quintptr data; };
    const Layout* layout = nullptr;
    quintptr base = 0, view = 0, model = 0, provider = 0;
    quint64 beginNs = 0, endNs = 0;
    QByteArray moduleHash;
    quint64 reads = 0;
    quint64 textUnits = 0;

    [[noreturn]] static void fail(const QString& code) { throw Failure{code}; }
    void read(quintptr address, void* result, SIZE_T length) {
        if (!address || length > 8 * 1024 * 1024 || ++reads > 2000000) fail("read-budget");
        SIZE_T copied = 0;
        if (!ReadProcessMemory(GetCurrentProcess(), reinterpret_cast<void*>(address), result, length, &copied)
            || copied != length) fail("decoded-data-unreadable");
    }
    quint64 u64(quintptr address) { quint64 value; read(address, &value, 8); return value; }
    quint32 u32(quintptr address) { quint32 value; read(address, &value, 4); return value; }
    quint8 u8(quintptr address) { quint8 value; read(address, &value, 1); return value; }
    double number(quintptr address) { double value; read(address, &value, 8); return value; }
    void requireTable(quintptr address, quintptr expected) {
        if (!address || u64(address) != base + expected) fail("decoded-object-layout-mismatch");
    }
    Span span(quintptr address, quint64 stride, quint64 maximum) {
        const auto start = u64(address), end = u64(address + 8), capacity = u64(address + 16);
        if (end < start || capacity < end || (end - start) % stride || (end - start) / stride > maximum)
            fail(QString("decoded-collection-layout-mismatch/stride=%1/max=%2/count=%3/capOrder=%4")
                .arg(stride).arg(maximum).arg(end >= start ? (end-start)/stride : 0).arg(capacity >= end));
        return {start, (end - start) / stride};
    }
    QString string(quintptr address) {
        const auto length = u64(address + 16), capacity = u64(address + 24);
        if (length > 16384 || capacity < length || capacity > 1024 * 1024) fail("decoded-string-limit");
        if ((textUnits += length) > 8 * 1024 * 1024) fail("decoded-text-budget");
        QByteArray bytes(int(length), 0);
        if (length) read(capacity > 15 ? u64(address) : address, bytes.data(), SIZE_T(length));
        return QString::fromUtf8(bytes);
    }
    QString qtString(quintptr address) {
        const auto size = u64(address + 16);
        if (size > 16384) fail("decoded-string-limit");
        if ((textUnits += size) > 8 * 1024 * 1024) fail("decoded-text-budget");
        QByteArray bytes(int(size * 2), 0);
        if (size) read(u64(address + 8), bytes.data(), SIZE_T(bytes.size()));
        return QString::fromUtf16(reinterpret_cast<const char16_t*>(bytes.constData()), qsizetype(size));
    }
    static QJsonObject page(const QJsonArray& source, int offset, int limit) {
        QJsonArray items;
        for (int i = offset; i < source.size() && items.size() < limit; ++i) items.append(source[i]);
        const bool more = qint64(offset) + items.size() < source.size();
        return {{"items", items}, {"offset", offset}, {"limit", limit}, {"total", source.size()},
            {"returned", items.size()}, {"truncated", more}, {"nextCursor", more ? QJsonValue(offset + items.size()) : QJsonValue()}};
    }
    quintptr metricData(quintptr identity) {
        const quintptr state = provider + layout->samplerOffset;
        const quintptr head = u64(state + 0x80);
        quintptr node = u64(head + 8), candidate = head;
        for (int depth = 0; !u8(node + 0x19); ++depth) {
            if (depth >= 64) fail("metric-index-depth");
            if (u64(node + 0x20) >= identity) { candidate = node; node = u64(node); }
            else node = u64(node + 0x10);
        }
        if (candidate == head || identity != u64(candidate + 0x20)) return 0;
        const auto data = span(state + 0x68, 8, 100000);
        const auto ordinal = u64(candidate + 0x28);
        if (ordinal >= data.count) fail("metric-index-invalid");
        return u64(data.begin + ordinal * 8);
    }
    Span timestamps() {
        const auto samplings = span(provider + layout->samplerOffset + 0x50, 8, 10000);
        if (!samplings.count) return {0, 0};
        const auto object = u64(samplings.begin);
        return span(u64(object + 0x88) + 0x10, 8, 2000000);
    }
    QList<Metric> metricCatalog() {
        QList<Metric> result;
        const auto delegates = span(view + layout->metricRowsOffset, layout->metricRowStride, 4096);
        const auto times = timestamps();
        for (quint64 rowOrdinal = 0; rowOrdinal < delegates.count; ++rowOrdinal) {
            const quintptr row = u64(delegates.begin + rowOrdinal * layout->metricRowStride);
            requireTable(row, layout->metricRowTable);
            const auto name = string(row + 0xc8);
            const auto series = span(row + 0x130, 16, 4096);
            for (quint64 index = 0; index < series.count; ++index) {
                if (result.size() >= 100000) fail("metric-catalog-limit");
                const quintptr descriptor = u64(series.begin + index * 16);
                const auto title = string(descriptor), suffix = string(descriptor + 0x20);
                const quintptr data = metricData(descriptor);
                if (data && span(data + 0x10, 8, 2000000).count != times.count) fail("metric-timestamp-count-mismatch");
                QJsonObject item{{"key", scopeKey() + QString(":r%1:s%2").arg(rowOrdinal).arg(index)},
                    {"sourceOrdinal", result.size()}, {"rowOrdinal", qint64(rowOrdinal)}, {"seriesOrdinal", qint64(index)},
                    {"rowLabel", name}, {"displayName", title}, {"metricSuffix", suffix},
                    {"unit", suffix.contains(".pct_") ? "percent" : "unknown"},
                    {"availability", data ? (times.count ? "available" : "empty") : "unavailable"},
                    {"sampleCount", qint64(times.count)}};
                result.append({item, data});
            }
        }
        return result;
    }
    QJsonObject samples(const Metric& metric, int offset, int limit) {
        if (!metric.data) return {{"items", QJsonArray{}}, {"total", 0}, {"returned", 0}, {"offset", offset},
            {"limit", limit}, {"availability", "unavailable"}, {"truncated", false}, {"nextCursor", QJsonValue()}};
        const auto times = timestamps(), values = span(metric.data + 0x10, 8, 2000000);
        if (times.count != values.count) fail("metric-timestamp-count-mismatch");
        const double maximum = number(metric.data + 0x28);
        QJsonArray items;
        for (quint64 i = quint64(offset); i < times.count && items.size() < limit; ++i) {
            const quint64 timestamp = u64(times.begin + i * 8);
            if (timestamp > quint64(INT64_MAX) || beginNs > quint64(INT64_MAX)) fail("timestamp-overflow");
            const qint64 relative = qint64(timestamp) - qint64(beginNs);
            const double value = number(values.begin + i * 8);
            const bool valid = std::isfinite(value) && value >= 0 && value <= maximum;
            items.append(QJsonObject{{"sourceOrdinal", qint64(i)}, {"timestampNs", QString::number(timestamp)},
                {"relativeTimeNs", relative}, {"displayTimeNs", qint64((layout->clipsEnd ?
                    std::clamp(timestamp, beginNs, endNs) : std::max(timestamp, beginNs)) - beginNs)},
                {"clipped", timestamp < beginNs || (layout->clipsEnd && timestamp > endNs)}, {"value", std::isfinite(value) ? QJsonValue(value) : QJsonValue()},
                {"availability", valid ? "available" : "unavailable"}, {"displayValid", valid}});
        }
        const bool more = quint64(offset) + quint64(items.size()) < times.count;
        return {{"items", items}, {"total", qint64(times.count)}, {"returned", items.size()}, {"offset", offset},
            {"limit", limit}, {"truncated", more}, {"nextCursor", more ? QJsonValue(offset + items.size()) : QJsonValue()}};
    }
    QJsonArray contexts() {
        const quintptr row = u64(view + layout->contextRowOffset);
        if (!row) fail("context-row-not-loaded");
        requireTable(row, layout->eventRowTable);
        if (u32(row + 0x17c) != layout->contextKind) fail("context-row-kind-mismatch");
        const auto intervals = span(row + 0x140, 0x78, 200000);
        QJsonArray result;
        for (quint64 i = 0; i < intervals.count; ++i) {
            const auto event = intervals.begin + i * 0x78;
            const auto start = u64(event + 0x28), end = u64(event + 0x30);
            if (u32(event + 0x68) != layout->contextKind || end < start) fail("context-interval-mismatch");
            if (u64(event + 0x70) > 1) fail("context-origin-flag-unknown");
            result.append(QJsonObject{{"sourceOrdinal", qint64(i)}, {"key", QString("context-interval/%1").arg(i)},
                {"label", qtString(event + 0x38)}, {"startNs", qint64(start)}, {"endNs", qint64(end)},
                {"durationNs", qint64(end - start)}, {"isCapturedContext", u64(event + 0x70) == 1},
                {"contextIdentityAvailability", "unknown"}, {"collectionOrigin", "viewerDecoded"}});
        }
        return result;
    }
    QJsonArray synchronization() {
        const auto source = span(provider + layout->syncOffset, 0x68, 100000);
        QJsonArray result;
        QHash<QString, QString> objectKeys;
        for (quint64 i = 0; i < source.count; ++i) {
            const auto event = source.begin + i * 0x68;
            const quint32 kind = u32(event), queue = u32(event + 0x18);
            if (kind > 1) fail("unknown-sync-kind");
            const auto start = u64(event + 8), end = u64(event + 16);
            if (start > quint64(INT64_MAX) || end > quint64(INT64_MAX) || (start && end < start)) fail("sync-time-invalid");
            QJsonArray objects;
            const auto refs = span(event + 0x20, 0x38, 128);
            for (quint64 j = 0; j < refs.count; ++j) {
                const auto object = refs.begin + j * 0x38;
                const auto objectKind = u32(object);
                const auto handle = u64(object + 8), value = u64(object + 16);
                const auto identity = QString("%1/%2").arg(objectKind).arg(handle);
                if (!objectKeys.contains(identity)) objectKeys.insert(identity, QString("sync-object/%1").arg(objectKeys.size()));
                objects.append(QJsonObject{{"sourceOrdinal", qint64(j)}, {"key", objectKeys[identity]},
                    {"typeCode", int(objectKind)}, {"typeName", string(object + 24)}, {"value", QString::number(value)}});
            }
            result.append(QJsonObject{{"sourceOrdinal", qint64(i)}, {"key", QString("sync-event/%1").arg(i)},
                {"kind", kind ? "signal" : "wait"}, {"queueIndex", int(queue)}, {"objects", objects},
                {"label", string(event + 0x40)}, {"startTimestampNs", start ? QJsonValue(QString::number(start)) : QJsonValue()},
                {"endTimestampNs", QString::number(end)}, {"startNs", start ? QJsonValue(qint64(start) - qint64(beginNs)) : QJsonValue()},
                {"endNs", qint64(end) - qint64(beginNs)}, {"intersectsCapture", end >= beginNs && start <= endNs},
                {"timeSemantics", "viewerDecodedInterval"}, {"startAvailability", start ? "available" : "unknown"}});
        }
        return result;
    }
};

inline QJsonObject Run(QApplication* application, const QString& query, const QString& key, int offset, int limit) {
    try { Reader reader(application); return reader.run(query, key, offset, limit); }
    catch (const Failure& error) { return {{"status", "error"}, {"code", error.code}, {"query", query}}; }
}
} // namespace DecodedTimeline
