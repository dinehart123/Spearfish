using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(ConditionalAttribute), true)]
public class ConditionalDrawer : PropertyDrawer
{
    bool Visible(SerializedProperty property)
    {
        var attr = (ConditionalAttribute)attribute;
        string path = property.propertyPath;
        int dot = path.LastIndexOf('.');
        string prefix = dot < 0 ? "" : path.Substring(0, dot + 1);

        foreach (var cond in attr.conditions)
        {
            bool any = false;
            foreach (var token in cond.Split('|'))
            {
                string t = token.Trim();
                bool negate = t.StartsWith("!");
                if (negate) t = t.Substring(1);
                var sib = property.serializedObject.FindProperty(prefix + t);
                bool v = sib != null && sib.propertyType == SerializedPropertyType.Boolean && sib.boolValue;
                if (v != negate) { any = true; break; }
            }
            if (!any) return false;
        }
        return true;
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (!Visible(property)) return -EditorGUIUtility.standardVerticalSpacing;   // takes no space at all
        float h = EditorGUI.GetPropertyHeight(property, new GUIContent(property.displayName, property.tooltip), true);
        if (attribute is SectionAttribute) h += EditorGUIUtility.singleLineHeight + 6f;
        return h;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (!Visible(property)) return;
        if (attribute is SectionAttribute sec)
        {
            var r = new Rect(position.x, position.y + 6f, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(r, sec.title, EditorStyles.boldLabel);
            position.y += EditorGUIUtility.singleLineHeight + 6f;
            position.height -= EditorGUIUtility.singleLineHeight + 6f;
        }
        EditorGUI.PropertyField(position, property, new GUIContent(property.displayName, property.tooltip), true);
    }
}
