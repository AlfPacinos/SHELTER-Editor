using UnityEditor;

namespace OFFalloutEditor
{
    /// <summary>Lets Quit in the Play mode editor end Play mode.</summary>
    [InitializeOnLoad]
    internal static class LeavePlayMode
    {
        static LeavePlayMode() { FalloutMapPlayEditor.LeavePlayMode = () => EditorApplication.isPlaying = false; }
    }
}
