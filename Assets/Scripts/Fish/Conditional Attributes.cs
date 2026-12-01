using UnityEngine;

/// <summary>
/// Inspector helpers: show a field only when sibling checkboxes say so.
/// Conditions are names of bool fields in the same class. Put '!' in front to require false, and use 'a|b' for "a or b".
/// All conditions given must hold. Example: [ShowIf("livesInKelpForests", "!schooling")]
/// </summary>
public abstract class ConditionalAttribute : PropertyAttribute
{
    public readonly string[] conditions;
    protected ConditionalAttribute(string[] conditions) { this.conditions = conditions; }
}

public class ShowIfAttribute : ConditionalAttribute
{
    public ShowIfAttribute(params string[] conditions) : base(conditions) { }
}

/// <summary>Like ShowIf, and also draws a bold title above the field (use it on the first field of a group).</summary>
public class SectionAttribute : ConditionalAttribute
{
    public readonly string title;
    public SectionAttribute(string title, params string[] conditions) : base(conditions) { this.title = title; }
}
