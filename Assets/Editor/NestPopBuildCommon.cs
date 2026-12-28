using UnityEditor;
namespace NestPop.Editor
{
    internal static class NestPopBuildCommon
    {
        internal static void Queue(EditorApplication.CallbackFunction resume)
        {
            EditorApplication.update-=resume;
            EditorApplication.update+=resume;
        }
        internal static bool TryResume(EditorApplication.CallbackFunction resume)
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)return false;
            EditorApplication.update-=resume;
            return true;
        }
    }
}
