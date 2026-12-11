using UnityEditor;

[CustomEditor(typeof(Readme))]
public sealed class ReadmeEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
    }
}
