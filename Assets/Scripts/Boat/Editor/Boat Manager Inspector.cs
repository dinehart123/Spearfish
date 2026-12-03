using UnityEditor;
using UnityEngine;

/// <summary>
/// Adds a "Boat sizes" table at the top of the Boat Manager: every boat on its own row with its own Length (meters),
/// the size it ends up as (long x wide x high), and a Show button. The normal fields stay below.
/// </summary>
[CustomEditor(typeof(BoatManager))]
public class BoatManagerInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var m = (BoatManager)target;
        serializedObject.Update();

        var tiers = serializedObject.FindProperty("tiers");
        EditorGUILayout.LabelField("Boat sizes (long side in meters)", EditorStyles.boldLabel);
        for (int i = 0; i < tiers.arraySize; i++)
        {
            var t = tiers.GetArrayElementAtIndex(i);
            var name = t.FindPropertyRelative("name");
            var length = t.FindPropertyRelative("length");
            var scale = t.FindPropertyRelative("extraScale");
            var height = t.FindPropertyRelative("heightOffset");
            var size = t.FindPropertyRelative("measuredSize").vector3Value;
            bool shown = serializedObject.FindProperty("startTier").intValue == i;

            EditorGUILayout.BeginHorizontal();
            var old = GUI.backgroundColor;
            if (shown) GUI.backgroundColor = new Color(0.6f, 1f, 0.7f);
            if (GUILayout.Button(shown ? "Showing" : "Show", GUILayout.Width(62)))
                serializedObject.FindProperty("startTier").intValue = i;
            GUI.backgroundColor = old;
            EditorGUILayout.LabelField(name.stringValue, GUILayout.MinWidth(80));
            EditorGUILayout.LabelField("Length", GUILayout.Width(44));
            length.floatValue = Mathf.Max(0.1f, EditorGUILayout.FloatField(length.floatValue, GUILayout.Width(48)));
            EditorGUILayout.LabelField("x", GUILayout.Width(12));
            scale.floatValue = Mathf.Max(0.01f, EditorGUILayout.FloatField(scale.floatValue, GUILayout.Width(40)));
            EditorGUILayout.LabelField("Up", GUILayout.Width(22));
            height.floatValue = EditorGUILayout.FloatField(height.floatValue, GUILayout.Width(44));
            EditorGUILayout.EndHorizontal();
            if (size != Vector3.zero)
                EditorGUILayout.LabelField("      now " + size.x.ToString("F1") + " long  x  " + size.z.ToString("F1") + " wide  x  " + size.y.ToString("F1") + " high", EditorStyles.miniLabel);
        }
        EditorGUILayout.HelpBox("Length is the boat's long side in meters. The 'x' number is a fine-tune size multiplier. 'Up' raises (or lowers) that boat in meters, so waves stop poking through its hull. 'Show' switches which boat is on the Boat object. The diver is about 1.85 m tall.", MessageType.None);

        if (serializedObject.ApplyModifiedProperties()) { /* OnValidate in BoatManager applies it live */ }

        EditorGUILayout.Space();
        DrawDefaultInspector();
    }
}
