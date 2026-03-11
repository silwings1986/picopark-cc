#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Callbacks;

namespace Game.Editor
{
    [InitializeOnLoad]
    internal static class InspectorRecoveryGuard
    {
        static InspectorRecoveryGuard()
        {
            AssemblyReloadEvents.beforeAssemblyReload += PrepareForReload;
        }

        [DidReloadScripts]
        private static void OnScriptsReloaded()
        {
            EditorApplication.delayCall += RecoverInspectorState;
        }

        private static void PrepareForReload()
        {
            RecoverInspectorState();
        }

        private static void RecoverInspectorState()
        {
            Selection.objects = System.Array.Empty<UnityEngine.Object>();

            var tracker = ActiveEditorTracker.sharedTracker;
            tracker.isLocked = false;
            tracker.ForceRebuild();
        }
    }
}
#endif
