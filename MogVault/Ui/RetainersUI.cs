using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using MogVault.Contract;
using MogVault.Store;
using Underlings.Modules;
using Underlings.Ui;
using Underlings.Ui.V2;

namespace MogVault.Ui;

[Module]
internal sealed class RetainersUI : ModuleUI
{
    private const uint Gil = 1;
    private const ushort RetainerGilContainer = 12000;
    private const int BagSlots = 175;
    private const uint InventoryIcon = 2;
    private const uint VentureItem = 21072;
    private static readonly (ContainerType Type, string Title)[] SectionTypes =
    [
        (ContainerType.RetainerBag, "SectionBags"),
        (ContainerType.RetainerEquipped, "SectionEquipped"),
        (ContainerType.RetainerCrystals, "SectionCrystals"),
        (ContainerType.RetainerMarket, "SectionMarket"),
    ];

    private (long Snapshot, bool FullJobNames) rowsKey = (-1, false);
    private Row[] rows = [];
    private bool sortDirty;
    private readonly HashSet<ulong> expanded = [];
    private readonly Dictionary<ulong, ItemSections.Section[]> contents = [];

    public override string Name => "Retainers";
    public override Enum Category => MogVaultCategory.Retainers;
    public override FontAwesomeIcon Icon => FontAwesomeIcon.UserTie;
    public override Action? Help => () => ImGui.TextUnformatted(T("Help"));
    public override string? Summary => rows.Length == 0 ? null : string.Format(T("Summary"), rows.Length, rows.Count(r => !r.Unavailable && VentureDone(r.Details)));

    public override void Draw()
    {
        Refresh();
        if (rows.Length == 0)
        {
            Widgets.TextMuted(T("Empty"), true);
            return;
        }

        using var table = ImRaii.Table("##mvRetainersTable", 7, ImGuiTableFlags.ScrollY | ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | Columns.TableFlags | ImGuiTableFlags.SortTristate,
                                       new System.Numerics.Vector2(0, ImGui.GetContentRegionAvail().Y));
        if (!table)
            return;

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn(T("Character"), Columns.Pinned | ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn(T("Retainer"), ImGuiTableColumnFlags.WidthStretch);
        Columns.Fixed(T("Job"), rows.Select(r => r.Job).MaxBy(t => ImGui.CalcTextSize(t).X) ?? "-");
        Columns.Icon(T("Gil"), GameText.ItemIcon(1), "999,999,999");
        Columns.Icon(T("Items"), InventoryIcon, "175/175");
        Columns.Icon(T("Venture"), GameText.ItemIcon(VentureItem), "23h 59m");
        Columns.Icon(T("Updated"), FontAwesomeIcon.Clock, "30d ago");
        Columns.HeadersRow();
        TableSort.Apply(ref rows, ref sortDirty, r => r.Mine, (r, column) => column switch
        {
            1 => r.Retainer,
            2 => r.Job,
            3 => r.Gil,
            4 => r.Details?.ItemCount,
            5 => r.Unavailable || r.Details is not { VentureId: > 0 } d ? null : d.VentureComplete,
            6 => r.Updated,
            _ => r.Character,
        });

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (expanded.Count > 0)
        {
            foreach (var row in rows)
                DrawRow(row, now);
            return;
        }

        var clipper = ImGui.ImGuiListClipper();
        clipper.Begin(rows.Length, ImGui.GetTextLineHeightWithSpacing());
        while (clipper.Step())
            for (var i = clipper.DisplayStart; i < clipper.DisplayEnd; i++)
                DrawRow(rows[i], now);

        clipper.End();
        clipper.Destroy();
    }

    private void DrawRow(Row row, long now)
    {
        var d = row.Details;
        ImGui.TableNextRow();
        var open = expanded.Contains(row.RetainerId);
        using (ImRaii.PushColor(ImGuiCol.Text, V2Palette.TextFaint, row.Unavailable))
        {
            ImGui.TableNextColumn();
            if (ImGui.Selectable($"##mvRetainer{row.RetainerId}", open, ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowItemOverlap))
                open = !open;
            ImGui.SameLine(0, 0);
            using (ImRaii.PushFont(UiBuilder.IconFont))
                ImGui.TextUnformatted((open ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight).ToIconString());
            ImGui.SameLine();
            ImGui.TextUnformatted(row.Character);
            Cell(row.Retainer);
            if (row.Unavailable && ImGui.IsItemHovered())
                ImGui.SetTooltip(T("UnavailableHint"));
            Cell(row.Job);
            Cell(row.Gil.ToString("N0"));
            Cell(d is { } items ? $"{items.ItemCount}/{BagSlots}" : "-");

            ImGui.TableNextColumn();
            if (row.Unavailable)
                ImGui.TextUnformatted(T("Unavailable"));
            else if (d is not { VentureId: > 0 } venture)
                ImGui.TextUnformatted("-");
            else if (venture.VentureComplete <= now)
                Widgets.TextColored(V2Palette.Success, T("VentureDone"));
            else
                ImGui.TextUnformatted(GameText.Duration(TimeSpan.FromSeconds(venture.VentureComplete - now)));

            Cell(GameText.Age(row.Updated));
        }

        if (!open)
        {
            expanded.Remove(row.RetainerId);
            return;
        }

        expanded.Add(row.RetainerId);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        DrawContents(row);
    }

    private void DrawContents(Row row) =>
        ItemSections.Draw($"##mvRetainerItems{row.RetainerId}", Contents(row), T("NoItems"));

    private ItemSections.Section[] Contents(Row row)
    {
        if (contents.TryGetValue(row.RetainerId, out var cached))
            return cached;
        var sections = ItemSections.Build(Plugin.P!.Query.Current.Find(row.OwnerId), row.RetainerId, SectionTypes.Select(t => (t.Type, T(t.Title))));
        contents[row.RetainerId] = sections;
        return sections;
    }

    private static void Cell(string text)
    {
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(text);
    }

    private static bool VentureDone(RetainerDetails? details) =>
        details is { VentureId: > 0 } d && d.VentureComplete <= DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private void Refresh()
    {
        var snapshot = Plugin.P!.Query.Current;
        var key = (Names.Key(snapshot), Plugin.P!.UseFullJobNames);
        if (key == rowsKey)
            return;
        rowsKey = key;
        contents.Clear();
        var me = Plugin.P!.CurrentCharacterId;
        rows = snapshot.Characters
            .Where(c => c.Kind == OwnerKind.Character)
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .SelectMany(c => c.Retainers.Select(r =>
            {
                var gil = c.Container(r.Id, RetainerGilContainer) is { } container
                    ? container.Stacks.Where(s => s.ItemId == Gil).Sum(s => container.QuantityOf(s))
                    : 0;
                var updated = Math.Max(r.Details?.UpdatedTicks ?? 0, c.Containers.Where(x => x.RetainerId == r.Id).Select(x => x.LastUpdatedTicks).DefaultIfEmpty().Max());
                var job = r.Details is { ClassJob: > 0 } d ? $"{GameText.ClassJob(d.ClassJob)} {d.Level}" : "-";
                return new Row(Names.Owner(snapshot, c), Names.Retainer(snapshot, r.Id, r.Name), job, gil, r.Details, updated, r.Unavailable, c.Id == me, c.Id, r.Id);
            }))
            .ToArray();
        sortDirty = true;
    }

    private sealed record Row(string Character, string Retainer, string Job, long Gil, RetainerDetails? Details, long Updated, bool Unavailable, bool Mine, ulong OwnerId, ulong RetainerId);

}

