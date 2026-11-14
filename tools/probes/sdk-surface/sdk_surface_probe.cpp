#include <cstdio>
#include <NGFX_GPUTrace_Common.h>

// Intentionally no injection, initialization, GPU device, capture, replay or
// report parsing. This checks the shipped public SDK's uninitialized behavior.
int main()
{
    bool injected = true;
    bool initialized = true;
    const auto injectionResult = NGFX_GPUTrace_IsInjected(&injected);
    const auto initializationResult = NGFX_GPUTrace_IsInitialized(&initialized);
    NGFX_GPUTrace_GetStatus_Params status{};
    status.version = NGFX_GPUTrace_GetStatus_Params_VER;
    status.status = NGFX_GPUTrace_Status_COUNT;
    const auto statusResult = NGFX_GPUTrace_GetStatus(&status);
    NGFX_GPUTrace_InjectionSettings defaults{};
    const auto defaultsResult = NGFX_GPUTrace_InjectionSettings_SetDefaults(&defaults);
    std::printf("{\"schema\":\"NsightSdkSurfaceProbeV1\",\"sdkVersion\":\"%s\","
        "\"activityStarted\":false,\"reportOpened\":false,"
        "\"isInjectedResult\":%d,\"injected\":%s,\"isInitializedResult\":%d,\"initialized\":%s,"
        "\"getStatusResult\":%d,\"setDefaultsResult\":%d",
        SDK_PROBE_VERSION, int(injectionResult), injected ? "true" : "false",
        int(initializationResult), initialized ? "true" : "false", int(statusResult), int(defaultsResult));
#ifdef SDK_HAS_ARTIFACT_API
    NGFX_ArtifactFileCount_Params count{};
    count.version = NGFX_ArtifactFileCount_Params_VER;
    const auto countResult = NGFX_GPUTrace_GetTraceFileCount(&count);
    NGFX_PathChar path[1024]{};
    NGFX_ArtifactFilePath_Params artifact{};
    artifact.version = NGFX_ArtifactFilePath_Params_VER;
    artifact.filePath = path;
    artifact.filePathCapacity = 1024;
    const auto pathResult = NGFX_GPUTrace_GetTraceFilePath(&artifact);
    std::printf(",\"artifactApiPresent\":true,\"getTraceFileCountResult\":%d,\"getTraceFilePathResult\":%d",
        int(countResult), int(pathResult));
#else
    std::printf(",\"artifactApiPresent\":false");
#endif
    std::printf("}\n");
    return injected || initialized || injectionResult != NGFX_Result_Success ||
        initializationResult != NGFX_Result_Success || defaultsResult != NGFX_Result_Success ? 1 : 0;
}
