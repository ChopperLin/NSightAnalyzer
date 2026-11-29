using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Cli;

// Named, deterministic views of already verified facts. No metric selection,
// diagnosis, or change to collection coverage belongs in this projection.
internal static class AgentResponseProjection
{
    private const int ConciseDescriptionMaxLength = 200;

    public static OperationResult Apply(OperationResult result, bool detail)
    {
        if (!result.IsSuccess || detail)
        {
            return result;
        }
        object? value = result.Value switch
        {
            RangeMetricsValue metrics => new
            {
                metrics.Scope,
                metrics.TableCount,
                metrics.RowCount,
                Metrics = CompactMetrics(metrics.Metrics),
            },
            FindMetricsValue metrics => new
            {
                metrics.Scope,
                metrics.Query,
                metrics.TableCount,
                metrics.RowCount,
                metrics.ScannedMetricCount,
                Metrics = CompactMetrics(metrics.Metrics),
                metrics.Execution,
            },
            RangeShadersValue shaders => new
            {
                shaders.Scope,
                Shaders = Map(shaders.Shaders, Shader),
            },
            InspectPassValue pass => new
            {
                pass.Event,
                pass.Sections,
                Metrics = pass.Metrics is null ? null : new
                {
                    pass.Metrics.TableCount,
                    pass.Metrics.RowCount,
                    Values = CompactMetrics(pass.Metrics.Values),
                },
                Shaders = pass.Shaders is null ? null : new
                {
                    pass.Shaders.Order,
                    pass.Shaders.TotalCount,
                    pass.Shaders.SampledCount,
                    pass.Shaders.TotalSampleCount,
                    pass.Shaders.ReturnedCount,
                    pass.Shaders.ReturnedSampleCount,
                    pass.Shaders.SampleCoveragePercent,
                    pass.Shaders.Truncated,
                    Items = pass.Shaders.Items.Select(Shader).ToArray(),
                },
                pass.InstructionMix,
                pass.Execution,
                pass.SectionErrors,
            },
            CompareRangesValue comparison => new
            {
                comparison.Target,
                comparison.Baseline,
                comparison.Durations,
                comparison.Sections,
                Metrics = comparison.Metrics is null ? null : new
                {
                    comparison.Metrics.DeltaDirection,
                    comparison.Metrics.DeltaFilter,
                    comparison.Metrics.TotalCount,
                    comparison.Metrics.MatchedCount,
                    comparison.Metrics.TargetOnlyCount,
                    comparison.Metrics.BaselineOnlyCount,
                    comparison.Metrics.NumericComparableCount,
                    comparison.Metrics.ChangedCount,
                    Deltas = Map(comparison.Metrics.Deltas, item => item with
                    {
                        Description = null,
                        BaselineDescription = null,
                    }),
                },
                comparison.Shaders,
                comparison.InstructionMix,
                comparison.Stalls,
                comparison.Execution,
            },
            TraceEventsValue events => new
            {
                Events = Map(events.Events, CompactEvent),
            },
            FindEventsValue events => new
            {
                events.Query,
                WithinScope = events.WithinScope is null ? null : CompactEvent(events.WithinScope),
                Ancestors = events.Ancestors.Select(CompactEvent).ToArray(),
                Events = Map(events.Events, CompactEvent),
                events.Execution,
            },
            FindRangesValue ranges => new
            {
                ranges.Query,
                WithinScope = ranges.WithinScope is null ? null : CompactEvent(ranges.WithinScope),
                Ancestors = ranges.Ancestors.Select(CompactEvent).ToArray(),
                Ranges = Map(ranges.Ranges, item => item with { Range = CompactOutline(item.Range) }),
                ranges.Execution,
            },
            TraceOutlineValue outline => new
            {
                outline.TotalEventCount,
                Ranges = Map(outline.Ranges, CompactOutline),
            },
            CaptureMetadataValue metadata => new
            {
                metadata.Trace,
                metadata.Scope,
                Fields = Map(metadata.Fields, CompactMetadataField),
            },
            _ => result.Value,
        };
        return result with { Value = value };
    }

    private static Page<object> CompactMetrics(Page<RangeMetricFact> page) =>
        Map(page, CompactMetric);

    private static object CompactMetric(RangeMetricFact item)
    {
        var precise = item.PreciseValue is not null &&
            !Equals(item.PreciseValue, item.DisplayValue)
            ? item.PreciseValue
            : null;
        return new
        {
            item.TableName,
            TableOccurrence = item.TableOccurrence > 0 ? (int?)item.TableOccurrence : null,
            item.RowName,
            RowOccurrence = item.RowOccurrence > 0 ? (int?)item.RowOccurrence : null,
            item.ColumnName,
            ColumnOccurrence = item.ColumnOccurrence > 0 ? (int?)item.ColumnOccurrence : null,
            item.SourceOrdinal,
            item.DisplayValue,
            PreciseValue = precise,
            item.Unit,
            Availability = item.Availability == "available" ? null : item.Availability,
        };
    }

    private static object Shader(RangeShaderFact shader)
    {
        var includeCorrelation =
            shader.Correlation.Availability != "unavailable" ||
            shader.Correlation.MissingPdb is not null ||
            shader.Correlation.SassDebugInfoAvailable ||
            shader.Correlation.SassToIlLineTableAvailable;
        return new
        {
            shader.Key,
            shader.SampleCount,
            SampleAvailability = shader.SampleAvailability == "available" ? null : shader.SampleAvailability,
            shader.MaximumTheoreticalWarps,
            shader.StaticRegisters,
            shader.LiveRegisters,
            shader.StaticInstructionCount,
            shader.SharedMemory,
            shader.CtaDimensions,
            shader.DependencyAttributedSampleCount,
            DependencySampleAvailability = shader.DependencySampleAvailability == "available"
                ? null
                : shader.DependencySampleAvailability,
            shader.AverageWarpLatency,
            Correlation = includeCorrelation ? shader.Correlation : null,
            TopStalls = shader.TopStalls.Count > 0 ? shader.TopStalls : null,
        };
    }

    private static EventFact CompactEvent(EventFact item) =>
        item.Key.Description.Length <= ConciseDescriptionMaxLength
            ? item
            : item with
            {
                Key = item.Key with
                {
                    Description = TruncateDescription(item.Key.Description),
                },
            };

    private static OutlineFact CompactOutline(OutlineFact item) =>
        item.Key.Description.Length <= ConciseDescriptionMaxLength
            ? item
            : item with
            {
                Key = item.Key with
                {
                    Description = TruncateDescription(item.Key.Description),
                },
            };

    private static string TruncateDescription(string text) =>
        text.Length <= ConciseDescriptionMaxLength
            ? text
            : text[..(ConciseDescriptionMaxLength - 3)] + "...";

    private static object CompactMetadataField(CaptureMetadataField field) => new
    {
        Section = string.Join(" / ", field.SectionPath.Select(section =>
            section.Occurrence > 0 ? $"{section.Name}[{section.Occurrence}]" : section.Name)),
        field.Name,
        Occurrence = field.Occurrence > 0 ? (int?)field.Occurrence : null,
        field.SourceOrdinal,
        field.Value,
        Availability = field.Availability == "available" ? null : field.Availability,
    };

    private static Page<TOut> Map<TIn, TOut>(Page<TIn> page, Func<TIn, TOut> project) =>
        new(page.Items.Select(project).ToArray(), page.Cursor, page.Limit,
            page.TotalCount, page.ReturnedCount, page.Truncated, page.NextCursor);
}
