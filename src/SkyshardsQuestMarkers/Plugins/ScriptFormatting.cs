using System.Globalization;
using Mutagen.Bethesda.Skyrim;

namespace SkyshardsQuestMarkers.Plugins;

/// <summary>Human-readable rendering of Papyrus VMAD property values.</summary>
internal static class ScriptFormatting
{
    public static string FormatValue(IScriptPropertyGetter property, PluginContext context) => property switch
    {
        IScriptObjectPropertyGetter o => FormatObject(o, context),
        IScriptObjectListPropertyGetter l => List(l.Objects.Select(o => FormatObject(o, context))),
        IScriptStringPropertyGetter s => Quote(s.Data),
        IScriptStringListPropertyGetter s => List(s.Data.Select(Quote)),
        IScriptIntPropertyGetter i => i.Data.ToString(CultureInfo.InvariantCulture),
        IScriptIntListPropertyGetter i => List(i.Data.Select(v => v.ToString(CultureInfo.InvariantCulture))),
        IScriptFloatPropertyGetter f => f.Data.ToString(CultureInfo.InvariantCulture),
        IScriptFloatListPropertyGetter f => List(f.Data.Select(v => v.ToString(CultureInfo.InvariantCulture))),
        IScriptBoolPropertyGetter b => b.Data ? "true" : "false",
        IScriptBoolListPropertyGetter b => List(b.Data.Select(v => v ? "true" : "false")),
        _ => $"<{property.GetType().Name}>",
    };

    public static string FormatObject(IScriptObjectPropertyGetter property, PluginContext context)
    {
        var formKey = property.Object.FormKey;
        var editorId = context.EditorIdOf(formKey) ?? "?";
        var alias = property.Alias >= 0 ? $" alias#{property.Alias}" : string.Empty;
        return $"{editorId} [{formKey}]{alias}";
    }

    private static string List(IEnumerable<string> items) => "[" + string.Join(", ", items) + "]";

    private static string Quote(string? value) => $"\"{value}\"";
}
