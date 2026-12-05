using UnityEngine;

namespace Survivor
{
    // Release builds (not Editor, not Development): Debug.Log and Debug.LogWarning are dropped before anything is
    // written, from our code and from plugins. Errors and exceptions are kept (rare, and needed to find crashes).
    // BuildScript also turns off the stack traces of Log / Warning in release builds (the costly part of a log).
    // Note: the text of a dropped log is still built at the call site, so never log every frame.
    public static class ReleaseLogging
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Apply()
        {
            if (Application.isEditor || Debug.isDebugBuild) return;
            Debug.unityLogger.filterLogType = LogType.Error; // keeps Error and Exception; drops Assert, Warning, Log
        }
    }
}
