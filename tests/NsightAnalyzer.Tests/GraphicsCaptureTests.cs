using System.Buffers.Binary;
using System.Text.Json;
using NsightAnalyzer.Adapters.NsightCapture2026_2;
using NsightAnalyzer.Cli;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;
using Xunit;

namespace NsightAnalyzer.Tests;

public sealed class GraphicsCaptureProjectionTests
{
    [Fact]
    public void InfoWhitelistsCaptureMetadataAndSeparatesProducerFromDecoder()
    {
        using var document = JsonDocument.Parse("""
        {
          "metadata_version": 1,
          "captured_frame": "2",
          "driver_vendor": "NVIDIA",
          "driver_version": "610.88",
          "graphics_apis": { "Vulkan": ["general"] },
          "has_unsupported_operation": false,
          "non_portable": "False",
          "nsight_version": "2026.2.0",
          "nsight_version_build_id": "37991608",
          "os_information": "Windows 11",
          "primary_api": "Vulkan",
          "primary_gpu": "Capture GPU",
          "process_name": "fixture",
          "process_environment": ["CAPTURE_SECRET=must-not-escape"],
          "request_time": "2026_08_24_01_53_02",
          "resolution": "2048x1152",
          "uuid": "fixture-uuid"
        }
        """);
        var artifact = Artifact();
        using var run = new CaptureReplayRun(document, CaptureReplayTargets.Verified2026_2,
            "ngfx-replay.metadata/v1", false);

        var value = CaptureMetadataProjection.ProjectInfo(
            document.RootElement, artifact, run);
        var serialized = JsonSerializer.Serialize(value);

        Assert.Equal("Capture GPU", value.Producer.PrimaryGpu);
        Assert.Equal("2026.2.0.0", value.Decoder.ProductVersion);
        Assert.Equal("officialVersionPinnedCli", value.Decoder.SupportLevel);
        Assert.DoesNotContain("CAPTURE_SECRET", serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("process_environment", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public void EventsRetainSourceIdentityAndCanFindRayTracingCalls()
    {
        using var document = JsonDocument.Parse("""
        [
          {"event_index":0,"function_name":"CaptureBegin","sequence_id":0,"thread_index":0},
          {"event_index":1,"function_name":"vkCmdBuildAccelerationStructuresKHR","thread_index":0},
          {"event_index":2,"function_name":"vkCmdTraceRaysKHR","thread_index":0},
          {"event_index":3,"function_name":"vkCmdDrawIndexed","thread_index":1}
        ]
        """);

        var value = CaptureMetadataProjection.ProjectEvents(
            document.RootElement, 0, 20, "Ray");

        var item = Assert.Single(value.Events.Items);
        Assert.Equal((2, 2, "vkCmdTraceRaysKHR"),
            (item.SourceOrdinal, item.EventIndex, item.FunctionName));
        Assert.Equal("absent", item.SequenceIdAvailability);
        Assert.Null(item.SequenceId);
    }

    [Fact]
    public void ObjectsKeepTypeCountsAndAccelerationStructureIdentities()
    {
        using var document = JsonDocument.Parse("""
        [
          {"access_flags":0,"api":"Vulkan","object_name":"TLAS_Main","type_name":"AccelerationStructureKHR","uid":41},
          {"access_flags":4,"api":"Vulkan","object_name":"BLAS_Static","type_name":"AccelerationStructureKHR","uid":42},
          {"access_flags":2,"api":"Vulkan","object_name":"Geometry","type_name":"Buffer","uid":43}
        ]
        """);

        var value = CaptureMetadataProjection.ProjectObjects(
            document.RootElement, 0, 20, ["AccelerationStructureKHR"], "TLAS");

        var type = Assert.Single(value.TypeCatalog,
            item => item.TypeName == "AccelerationStructureKHR");
        Assert.Equal(2, type.Count);
        var item = Assert.Single(value.Objects.Items);
        Assert.Equal((41L, 0, "TLAS_Main", 0UL),
            (item.Uid, item.UidOccurrence, item.ObjectName, item.AccessFlags));
        Assert.Equal(1, value.Objects.TotalCount);
    }

    [Fact]
    public void DuplicateEventIndexesFailClosedAndObjectUidsKeepOccurrences()
    {
        using var events = JsonDocument.Parse("""
        [
          {"event_index":1,"function_name":"A","thread_index":0},
          {"event_index":1,"function_name":"B","thread_index":0}
        ]
        """);
        using var objects = JsonDocument.Parse("""
        [
          {"access_flags":0,"api":"Vulkan","object_name":"A","type_name":"Buffer","uid":1},
          {"access_flags":0,"api":"Vulkan","object_name":"B","type_name":"Buffer","uid":1}
        ]
        """);

        Assert.Throws<CaptureMetadataSchemaException>(() =>
            CaptureMetadataProjection.ProjectEvents(events.RootElement, 0, 20, null));
        var objectValue = CaptureMetadataProjection.ProjectObjects(
            objects.RootElement, 0, 20, [], null);
        Assert.Equal([0, 1], objectValue.Objects.Items.Select(item => item.UidOccurrence));
    }

    [Fact]
    public void UnsupportedOperationFlagPreventsCompleteCatalogClaims()
    {
        using var supported = JsonDocument.Parse(
            """{"metadata_version":1,"has_unsupported_operation":false}""");
        using var unsupported = JsonDocument.Parse(
            """{"metadata_version":1,"has_unsupported_operation":true}""");

        Assert.False(CaptureMetadataProjection.ProjectHasUnsupportedOperations(
            supported.RootElement));
        Assert.True(CaptureMetadataProjection.ProjectHasUnsupportedOperations(
            unsupported.RootElement));
    }

    private static CaptureArtifact Artifact() => new(
        @"D:\fixture.ngfx-capture",
        "fixture.ngfx-capture",
        123,
        DateTime.UnixEpoch,
        "localWeak",
        "localWeak:fixture",
        null,
        "fixture.ngfx-capture:123:0");
}

public sealed class GraphicsCaptureCommandLineTests
{
    [Fact]
    public void CaptureOperationsAcceptOnlyTheirBoundedFilters()
    {
        var objects = CommandLine.Parse([
            "capture.objects", "frame.ngfx-capture",
            "--type", "Buffer",
            "--type", "AccelerationStructureKHR",
            "--name-contains", "TLAS",
            "--cursor", "2",
            "--limit", "5",
            "--replayer", @"C:\Nsight\ngfx-replay.exe",
        ]);
        var events = CommandLine.Parse([
            "capture.events", "frame.ngfx-capture",
            "--name-contains", "TraceRays",
        ]);

        Assert.True(objects.IsSuccess, objects.Error);
        Assert.Equal(["Buffer", "AccelerationStructureKHR"],
            objects.Command!.CaptureObjectTypes);
        Assert.Equal("TLAS", objects.Command.RangeNameContains);
        Assert.Equal((2, 5), (objects.Command.Cursor, objects.Command.Limit));
        Assert.True(events.IsSuccess, events.Error);
        Assert.False(CommandLine.Parse([
            "capture.events", "frame.ngfx-capture", "--type", "Buffer"]).IsSuccess);
        Assert.False(CommandLine.Parse([
            "trace.events", "frame.ngfx-gputrace", "--replayer", "x"]).IsSuccess);
    }

    [Fact]
    public void CaptureTargetIsOneExactFixtureVerifiedBuild()
    {
        var target = CaptureReplayTargets.Verified2026_2;
        Assert.Equal("2026.2.0.0", target.ProductVersion);
        Assert.Equal("37991608", target.ProductBuild);
        Assert.Equal("NsightGraphicsCaptureMetadataV1", target.CompatibilityProfile);
        Assert.DoesNotContain('*', target.VersionOutput);
        var viewer = CaptureViewerTargets.Verified2026_2;
        Assert.Equal("2026.2.0.0", viewer.ProductVersion);
        Assert.Equal("37991608", viewer.ProductBuild);
        Assert.Equal("NsightGraphicsCaptureReplayV1", viewer.CompatibilityProfile);
    }

    [Fact]
    public void OfflineReplayOperationsExposePagingAndExactEventScopeOnly()
    {
        var outline = CommandLine.Parse([
            "capture.event-outline", "frame.ngfx-capture",
            "--cursor", "20", "--limit", "50",
            "--viewer", @"C:\Nsight\ngfx-ui.exe",
        ]);
        var parameters = CommandLine.Parse([
            "capture.event-parameters", "frame.ngfx-capture",
            "--event-path", "0.57.1.40",
        ]);

        Assert.True(outline.IsSuccess, outline.Error);
        Assert.Equal((20, 50), (outline.Command!.Cursor, outline.Command.Limit));
        Assert.True(parameters.IsSuccess, parameters.Error);
        Assert.Equal("0.57.1.40", parameters.Command!.EventPath);
        Assert.False(CommandLine.Parse([
            "capture.event-parameters", "frame.ngfx-capture"]).IsSuccess);
        Assert.False(CommandLine.Parse([
            "capture.event-parameters", "frame.ngfx-capture",
            "--event-ordinal", "4", "--event-path", "0.3"]).IsSuccess);
        Assert.False(CommandLine.Parse([
            "capture.event-outline", "frame.ngfx-capture",
            "--session-idle-timeout-ms", "10000"]).IsSuccess);

        foreach (var operation in new[]
                 {
                     "capture.event-state", "capture.event-bindings",
                     "capture.event-shaders", "capture.current-targets",
                     "capture.event-resources",
                 })
        {
            var scoped = CommandLine.Parse([
                operation, "frame.ngfx-capture",
                "--event-ordinal", "106", "--cursor", "1", "--limit", "5",
            ]);
            Assert.True(scoped.IsSuccess, scoped.Error);
            Assert.Equal((106, 1, 5),
                (scoped.Command!.EventOrdinal, scoped.Command.Cursor, scoped.Command.Limit));
        }

        var details = CommandLine.Parse([
            "capture.object-details", "frame.ngfx-capture",
            "--source-ordinal", "17", "--limit", "10",
        ]);
        Assert.True(details.IsSuccess, details.Error);
        Assert.Equal(17, details.Command!.MetricSourceOrdinal);
        Assert.False(CommandLine.Parse([
            "capture.object-details", "frame.ngfx-capture"]).IsSuccess);

        var export = CommandLine.Parse([
            "capture.export-current-target", "frame.ngfx-capture",
            "--event-ordinal", "106", "--target-ordinal", "0",
        ]);
        Assert.True(export.IsSuccess, export.Error);
        Assert.Equal(0, export.Command!.CaptureTargetOrdinal);
        Assert.False(CommandLine.Parse([
            "capture.export-current-target", "frame.ngfx-capture",
            "--event-ordinal", "106"]).IsSuccess);

        var pixel = CommandLine.Parse([
            "capture.current-target-pixel", "frame.ngfx-capture",
            "--event-path", "0.57.1.40", "--target-ordinal", "0",
            "--x", "12", "--y", "34",
        ]);
        Assert.True(pixel.IsSuccess, pixel.Error);
        Assert.Equal((0, 12, 34),
            (pixel.Command!.CaptureTargetOrdinal, pixel.Command.PixelX, pixel.Command.PixelY));
        Assert.False(CommandLine.Parse([
            "capture.current-target-pixel", "frame.ngfx-capture",
            "--event-ordinal", "106", "--target-ordinal", "0", "--x", "12",
        ]).IsSuccess);
    }
}

public sealed class GraphicsCaptureViewerProjectionTests
{
    [Fact]
    public void OutlineKeepsHierarchyAndClassifiesFrameMarkerAndApiCall()
    {
        using var document = JsonDocument.Parse("""
        {
          "eventTree": {
            "offset": 0, "limit": 20, "maxDepth": 64,
            "includeItemData": false, "totalCountExact": true,
            "returnedCount": 3, "totalCount": 3, "visitedCount": 3,
            "hasMore": false, "truncated": false,
            "selectedColumns": [0,1,4],
            "headers": [
              {"column":0,"display":"Description"},
              {"column":1,"display":"Event"},
              {"column":4,"display":"Object"}
            ],
            "nodes": [
              {"ordinal":0,"path":[0],"depth":0,"childCount":1,"cells":[
                {"column":0,"display":"Frame 1"},{"column":1,"display":"0 - 1"},{"column":4,"display":null}]},
              {"ordinal":1,"path":[0,0],"depth":1,"childCount":1,"cells":[
                {"column":0,"display":"Main Pass"},{"column":1,"display":"0 - 1"},{"column":4,"display":null}]},
              {"ordinal":2,"path":[0,0,0],"depth":2,"childCount":0,"cells":[
                {"column":0,"display":"vkCmdDrawIndexed(VkCommandBuffer c, uint32_t indexCount = 36)"},
                {"column":1,"display":1},{"column":4,"display":"CommandBuffer_1"}]}
            ]
          }
        }
        """);

        var value = CaptureViewerProjection.ProjectOutline(
            document.RootElement, 0, 20);

        Assert.Equal(["frame", "marker", "apiCall"],
            value.Events.Items.Select(item => item.Kind));
        Assert.Equal("absent", value.Events.Items[0].ObjectAvailability);
        var draw = value.Events.Items[2];
        Assert.Equal("vkCmdDrawIndexed", draw.Key.Name);
        Assert.Equal([0, 0, 0], draw.Key.TreePath);
        Assert.Equal((1, 1), (draw.Key.StartEventIndex, draw.Key.EndEventIndex));
        Assert.Equal("CommandBuffer_1", draw.Object);
        Assert.Equal("available", draw.ObjectAvailability);
    }

    [Fact]
    public void ParametersRequireVerifiedSelectionAndPreserveTypedTree()
    {
        using var document = JsonDocument.Parse("""
        {
          "selectionMatchesTarget": true,
          "eventSelector": {"kind":"ordinal","value":106},
          "targetSelection": {
            "valid":true,"preorderOrdinal":106,"path":[0,57,1,40],"row":40,"column":0,
            "cells":["vkCmdDrawIndexed(VkCommandBuffer commandBuffer = 'cb', uint32_t indexCount = 36)",104,null,null,"cb"]
          },
          "currentSelection": {
            "valid":true,"preorderOrdinal":106,"path":[0,57,1,40],"row":40,"column":0,
            "cells":["vkCmdDrawIndexed(VkCommandBuffer commandBuffer = 'cb', uint32_t indexCount = 36)",104,null,null,"cb"]
          },
          "parameters": {
            "limit":1000,"maxDepth":64,"includeItemData":false,
            "totalCountExact":true,"truncated":false,"returnedCount":2,"totalCount":2,
            "selectedColumns":[0,1,2],
            "headers":[
              {"column":0,"display":"Name"},{"column":1,"display":"Value"},{"column":2,"display":"Type"}
            ],
            "nodes":[
              {"path":[0],"depth":0,"cells":[
                {"column":0,"display":"commandBuffer"},{"column":1,"display":"cb"},{"column":2,"display":"VkCommandBuffer"}]},
              {"path":[1],"depth":0,"cells":[
                {"column":0,"display":"indexCount"},{"column":1,"display":36},{"column":2,"display":"uint32_t"}]}
            ]
          }
        }
        """);

        var value = CaptureViewerProjection.ProjectParameters(
            document.RootElement, 106, null);

        Assert.Equal("vkCmdDrawIndexed", value.Command);
        Assert.Equal(106, value.Scope.PreorderOrdinal);
        Assert.Equal(36L, value.Parameters[1].Value);
        Assert.Equal("integer", value.Parameters[1].ValueKind);
        Assert.Equal(["indexCount"], value.Parameters[1].Path);
        Assert.Equal("uint32_t", value.Parameters[1].DeclaredType);
    }

    [Fact]
    public void EventFactTablesPreserveStageScopeDuplicateHeadersAndAvailability()
    {
        using var document = JsonDocument.Parse("""
        {
          "selectionMatchesTarget":true,
          "eventSelector":{"kind":"ordinal","value":106},
          "targetSelection":{"valid":true,"preorderOrdinal":106,"path":[0,57,1,40],"row":40,"column":0,
            "cells":["vkCmdDrawIndexed(VkCommandBuffer c)",104,null,null,"cb"]},
          "currentSelection":{"valid":true,"preorderOrdinal":106,"path":[0,57,1,40],"row":40,"column":0,
            "cells":["vkCmdDrawIndexed(VkCommandBuffer c)",104,null,null,"cb"]},
          "factFamily":"shaders",
          "modelCounts":{"shaderStageModels":13},
          "tables":[{
            "semantic":"shader","context":"Vertex Shader",
            "export":{"limit":5000,"maxDepth":64,"includeItemData":false,
              "totalCountExact":true,"truncated":false,"returnedCount":2,"totalCount":2,
              "headers":[{"column":0,"display":1},{"column":1,"display":2}],
              "nodes":[
                {"path":[0],"depth":0,"cells":[{"column":0,"display":"Source"},{"column":1,"display":"ShaderEXT_2780"}]},
                {"path":[1],"depth":0,"cells":[{"column":0,"display":"Shader Object"},{"column":1,"display":"ShaderEXT_2780"}]}
              ]}
          }]
        }
        """);

        var value = CaptureViewerProjection.ProjectEventFacts(
            document.RootElement, 106, null, "shaders", 0, 20);

        Assert.Equal("Vertex Shader", Assert.Single(value.Tables).Context);
        Assert.Equal(["Property", "Value"],
            value.Tables[0].Columns.Select(column => column.Name));
        Assert.Equal(2, value.Rows.TotalCount);
        Assert.Equal("ShaderEXT_2780", value.Rows.Items[0].Fields[1].Value);
        Assert.Contains(value.Availability,
            item => item.Name == "inventory" && item.Availability == "available");
        Assert.Contains(value.Availability,
            item => item.Name == "source" && item.Availability == "unavailable");
    }

    [Fact]
    public void ObjectDetailsKeepMetadataIdentityPropertyTreeAndPagedUsage()
    {
        using var document = JsonDocument.Parse("""
        {
          "objectIdentity":{"sourceOrdinal":17,"uid":175,"uidOccurrence":0,"name":"Buffer_175","type":"Buffer"},
          "selectionMatchesTarget":true,
          "targetSelection":{"valid":true,"path":[0],"cells":["Buffer_175","Buffer"]},
          "currentSelection":{"valid":true,"path":[0],"cells":["Buffer_175","Buffer"]},
          "properties":{"limit":5000,"maxDepth":64,"includeItemData":false,
            "totalCountExact":true,"truncated":false,"returnedCount":2,"totalCount":2,
            "selectedColumns":[0,1],
            "headers":[{"column":0,"display":"Name"},{"column":1,"display":"Value"}],
            "nodes":[
              {"ordinal":0,"path":[0],"depth":0,"cells":[{"column":0,"display":"Buffer_175"},{"column":1,"display":"Buffer"}]},
              {"ordinal":1,"path":[0,0],"depth":1,"cells":[{"column":0,"display":"UID"},{"column":1,"display":175}]}
            ]},
          "usages":{"totalCountExact":true,"truncated":false,"returnedCount":1,"totalCount":1,
            "selectedColumns":[0,1,2],
            "headers":[{"column":0,"display":"Event"},{"column":1,"display":"Usage"},{"column":2,"display":"Description"}],
            "nodes":[{"path":[0],"depth":0,"cells":[
              {"column":0,"display":104},{"column":1,"display":["READ"]},{"column":2,"display":"vkCmdDrawIndexed"}]}]}
        }
        """);
        var key = new CaptureObjectFact(
            17, 175, 0, "Vulkan", "Buffer", "Buffer_175", 4);

        var value = CaptureViewerProjection.ProjectObjectDetails(
            document.RootElement, key, 0, 20);

        Assert.Equal(key, value.Object);
        Assert.Equal(2, value.Properties.Count);
        var usage = Assert.Single(value.Usages.Items);
        Assert.Equal((104, "READ", "vkCmdDrawIndexed"),
            (usage.EventIndex, usage.Usage, usage.Description));
        Assert.Equal("unavailable", value.RelationsAvailability);
    }

    [Theory]
    [InlineData(0, "Color 0")]
    [InlineData(1, "Depth")]
    public void LiveTargetExportKeepsExactScopeAndValidatesRetainedPng(
        int targetOrdinal,
        string targetName)
    {
        var path = Path.Combine(Path.GetTempPath(), $"nsight-target-{Guid.NewGuid():N}.png");
        try
        {
            var bytes = new byte[32];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }
                .CopyTo(bytes, 0);
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16, 4), 1637);
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20, 4), 1131);
            File.WriteAllBytes(path, bytes);
            using var document = JsonDocument.Parse($$"""
            {
              "selectionMatchesTarget":true,"finalSelectionMatchesTarget":true,
              "liveReplayStopped":true,"exportComplete":true,
              "exportActionTriggered":true,"exportActionCount":1,
              "eventSelector":{"kind":"ordinal","value":106},
              "targetSelection":{"valid":true,"preorderOrdinal":106,"path":[0,57,1,40],"row":40,"column":0,
                "cells":["vkCmdDrawIndexed(VkCommandBuffer c)",104,null,null,"cb"]},
              "currentSelection":{"valid":true,"preorderOrdinal":106,"path":[0,57,1,40],"row":40,"column":0,
                "cells":["vkCmdDrawIndexed(VkCommandBuffer c)",104,null,null,"cb"]},
              "currentTargetOpenRow":{{targetOrdinal}},
              "currentTargetName":{{JsonSerializer.Serialize(targetName)}},
              "exportPath":{{JsonSerializer.Serialize(path)}},"exportByteLength":32
            }
            """);

            var value = CaptureViewerProjection.ProjectLiveTargetExport(
                document.RootElement, 106, null, targetOrdinal);

            Assert.Equal((106, targetOrdinal, targetName),
                (value.Scope.PreorderOrdinal, value.TargetOrdinal, value.TargetName));
            Assert.Equal((1637, 1131, 32L),
                (value.Export.Width, value.Export.Height, value.Export.ByteLength));
            Assert.Equal(64, value.Export.Sha256.Length);
            Assert.True(value.Export.Retained);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Theory]
    [InlineData(0, "Color 0")]
    [InlineData(1, "Depth")]
    public void LiveTargetPixelPreservesChannelsAndUnavailableHistory(
        int targetOrdinal,
        string targetName)
    {
        using var document = JsonDocument.Parse($$"""
        {
          "selectionMatchesTarget":true,"finalSelectionMatchesTarget":true,
          "liveReplayStopped":true,"pixelComplete":true,
          "eventSelector":{"kind":"ordinal","value":106},
          "targetSelection":{"valid":true,"preorderOrdinal":106,"path":[0,57,1,40],"row":40,"column":0,
            "cells":["vkCmdDrawIndexed(VkCommandBuffer c)",104,null,null,"cb"]},
          "currentSelection":{"valid":true,"preorderOrdinal":106,"path":[0,57,1,40],"row":40,"column":0,
            "cells":["vkCmdDrawIndexed(VkCommandBuffer c)",104,null,null,"cb"]},
          "currentTargetOpenRow":{{targetOrdinal}},
          "currentTargetName":{{JsonSerializer.Serialize(targetName)}},
          "pixelX":0,"pixelY":0,"pixelWidth":1637,"pixelHeight":1131,
          "pixel":{
            "channels":["Red","Alpha"],
            "values":{"limit":100,"maxDepth":2,"includeItemData":false,
              "totalCountExact":true,"truncated":false,"returnedCount":2,"totalCount":2,
              "selectedColumns":[0,1],
              "headers":[{"column":0,"display":"Color"},{"column":1,"display":"Post Processed Color"}],
              "nodes":[
                {"path":[0],"depth":0,"cells":[{"column":0,"display":"0.20000"},{"column":1,"display":"0.25000"}]},
                {"path":[1],"depth":0,"cells":[{"column":0,"display":"1.00000"},{"column":1,"display":"1.00000"}]}
              ]}
          }
        }
        """);

        var value = CaptureViewerProjection.ProjectLiveTargetPixel(
            document.RootElement, 106, null, targetOrdinal, 0, 0);

        Assert.Equal((targetOrdinal, targetName), (value.TargetOrdinal, value.TargetName));
        Assert.Equal((1637, 1131, 2),
            (value.Width, value.Height, value.Channels.Count));
        Assert.Equal(0.2m, value.Channels[0].RawValue);
        Assert.Equal(0.25m, value.Channels[0].PostProcessedValue);
        Assert.Equal("available", value.Channels[0].RawAvailability);
        Assert.Equal("unavailable", value.PixelHistoryAvailability);
        Assert.Equal("startedSampledStopped", value.ReplayLifecycle);
    }
}

public sealed class GraphicsCaptureResponseBudgetTests
{
    [Fact]
    public void WideObjectPagesKeepAStablePrefixAndContinuation()
    {
        var items = Enumerable.Range(0, 100)
            .Select(index => new CaptureObjectFact(
                index, index, 0, "Vulkan", "Buffer",
                index.ToString() + new string('x', 16_000), 0))
            .ToArray();
        var value = new CaptureObjectsValue(
            [new(0, "Vulkan", "Buffer", items.Length)],
            new(items, 0, items.Length, items.Length, items.Length, false, null));

        var fitted = ResponseBudget.Fit("capture.objects",
            OperationResult.Success(value), detail: false, compact: true);
        var page = Assert.IsType<CaptureObjectsValue>(fitted.Value).Objects;

        Assert.InRange(page.ReturnedCount, 1, items.Length - 1);
        Assert.Equal(page.ReturnedCount, page.NextCursor);
        Assert.True(page.Truncated);
        Assert.Contains(fitted.Warnings!, warning =>
            warning.Code == ResponseBudget.PageReducedWarningCode);
        Assert.True(JsonRenderer.Render(
            new("capture.objects", SchemaVersion.V2, fitted), compact: true).WithinBound);
    }

    [Fact]
    public void WideOutlinePagesKeepAStablePrefixAndContinuation()
    {
        var items = Enumerable.Range(0, 100)
            .Select(index => new CaptureEventOutlineFact(
                new(index, [0, index], index, index,
                    index + new string('x', 16_000)),
                1, 0, "apiCall", null, "absent"))
            .ToArray();
        var value = new CaptureEventOutlineValue(
            new(items, 0, items.Length, items.Length, items.Length, false, null));

        var fitted = ResponseBudget.Fit("capture.event-outline",
            OperationResult.Success(value), detail: false, compact: true);
        var page = Assert.IsType<CaptureEventOutlineValue>(fitted.Value).Events;

        Assert.InRange(page.ReturnedCount, 1, items.Length - 1);
        Assert.Equal(page.ReturnedCount, page.NextCursor);
        Assert.True(page.Truncated);
        Assert.True(JsonRenderer.Render(
            new("capture.event-outline", SchemaVersion.V2, fitted), compact: true).WithinBound);
    }
}
