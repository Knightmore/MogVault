using System.Numerics;
using Dalamud.Bindings.ImGui;
using MogVault.Contract;
using MogVault.Store;
using Underlings.Ui;
using Underlings.Ui.V2;

namespace MogVault.Ui;

internal static class ItemSections
{
    private const uint HqItemOffset = 1000000;

    public static Section[] Build(CharacterData? owner, ulong subId, IEnumerable<(ContainerType Type, string Title)> types) =>
    [
        .. types
            .Select(t => new Section(t.Title, [.. (owner?.Containers ?? [])
                .Where(c => c.RetainerId == subId && c.Type == t.Type)
                .SelectMany(c => c.Stacks.Select(s => (Stack: s, Qty: c.QuantityOf(s))))
                .GroupBy(x => x.Stack.ItemIdHq)
                .Select(g => new Entry(g.First().Stack.ItemId, g.First().Stack.IsHq, g.Sum(x => x.Qty), GameText.Item(g.First().Stack.ItemId), GameText.ItemIcon(g.First().Stack.ItemId)))
                .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)]))
            .Where(s => s.Items.Length > 0),
    ];

    public static void Draw(string id, Section[] sections, string empty)
    {
        var clipMin = ImGui.GetWindowDrawList().GetClipRectMin();
        var clipMax = ImGui.GetWindowDrawList().GetClipRectMax();
        var start = ImGui.GetCursorScreenPos();
        var right = ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X;
        ImGui.PushClipRect(new Vector2(clipMin.X, clipMin.Y), new Vector2(right, clipMax.Y), false);
        if (sections.Length == 0)
            Widgets.TextMuted(empty);
        for (var s = 0; s < sections.Length; s++)
        {
            var section = sections[s];
            Widgets.TextMuted(string.Format(section.Title, section.Items.Length));
            IconGrid.Flow($"{id}-{s}", section.Items.Length, right - start.X,
                i => new IconCell(section.Items[i].IconId, Badge: section.Items[i].Qty > 1 ? section.Items[i].Qty.ToString("N0") : null),
                i => GameItemTooltip.ShowOnHover(section.Items[i].Hq ? section.Items[i].ItemId + HqItemOffset : section.Items[i].ItemId));
        }

        ImGui.PopClipRect();
    }

    public sealed record Section(string Title, Entry[] Items);

    public sealed record Entry(uint ItemId, bool Hq, long Qty, string Name, uint IconId);
}
