using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Utility.Raii;
using MogVault.Contract;
using MogVault.Game;
using MogVault.Store;
using Underlings.IPC;
using Underlings.Modules;
using Underlings.Ui;
using Underlings.Ui.V2;
using UnderlingsSvc = Underlings.Svc;

namespace MogVault.Ui;

[Module]
internal sealed class CollectionsUI : ModuleUI
{
    private const int MaxOwnersInTooltip = 12;
    private const int MaxSourcesInTooltip = 8;
    private const uint CardArtIcon = 88000;
    private const int MaxShopRows = 500;

    private long rowsKey = -1;
    private (string Name, ulong Id, int[] Owned)[] rows = [];
    private bool sortDirty;

    private bool selectDetails;
    private bool selectKind;
    private ulong detailOwner;
    private int detailKind;
    private int filter;
    private int market;
    private bool cardArt;
    private string search = string.Empty;
    private object? detailState;
    private (CollectionEntry Entry, int Owners)[] shown = [];
    private CharacterData[] holders = [];
    private int ownedCount;
    private int totalCount;
    private (uint ItemId, uint AmountToBuy)[]? toBuy;

    public override string Name => "Collections";
    public override Enum Category => MogVaultCategory.Characters;
    public override FontAwesomeIcon Icon => FontAwesomeIcon.Star;

    public override void Draw()
    {
        Refresh();
        if (rows.Length == 0)
        {
            Widgets.TextMuted(T("Empty"), true);
            return;
        }

        using var bar = ImRaii.TabBar("##mvCollectionTabs");
        if (!bar)
            return;

        if (ImGui.BeginTabItem(T("Summary")))
        {
            DrawSummary();
            ImGui.EndTabItem();
        }

        var select = selectDetails ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
        selectDetails = false;
        if (ImGui.BeginTabItem(T("Details"), select))
        {
            DrawDetails();
            ImGui.EndTabItem();
        }
    }

    private void DrawSummary()
    {
        var sources = Plugin.P!.Collections.Sources;
        using var table = ImRaii.Table("##mvCollectionsTable", sources.Length + 1,
                                       ImGuiTableFlags.ScrollX | ImGuiTableFlags.ScrollY | ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingFixedFit | Columns.TableFlags | ImGuiTableFlags.SortTristate,
                                       new Vector2(0, ImGui.GetContentRegionAvail().Y));
        if (!table)
            return;

        ImGui.TableSetupScrollFreeze(1, 1);
        ImGui.TableSetupColumn(T("Character"), Columns.Pinned);
        foreach (var source in sources)
            Columns.Icon(T(source.Kind.ToString()), KindIcon(source.Kind), "9999/9999", ImGuiTableColumnFlags.PreferSortDescending);
        Columns.HeadersRow();
        TableSort.Apply(ref rows, ref sortDirty, r => r.Id == Plugin.P!.CurrentCharacterId, (r, column) => column == 0 ? r.Name : r.Owned[column - 1]);

        foreach (var (name, id, owned) in rows)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(name);
            for (var i = 0; i < sources.Length; i++)
            {
                ImGui.TableNextColumn();
                var total = sources[i].RowIds.Length;
                var text = $"{owned[i]}/{total}";
                if (owned[i] >= total)
                    Widgets.TextColored(V2Palette.Success, text);
                else
                    ImGui.TextUnformatted(text);
                if (!ImGui.IsItemHovered())
                    continue;
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                if (total > 0)
                    ImGui.SetTooltip(string.Format(T("Tooltip"), 100 * owned[i] / total, total - owned[i]));
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                {
                    detailOwner = id;
                    detailKind = i;
                    selectDetails = true;
                    selectKind = true;
                }
            }
        }
    }

    private static uint KindIcon(CollectionKind kind) => kind switch
    {
        CollectionKind.Mounts => 58,
        CollectionKind.Minions => 59,
        CollectionKind.Orchestrion => 67,
        CollectionKind.Emotes => 9,
        CollectionKind.FashionAccessories => 86,
        CollectionKind.Facewear => 92,
        CollectionKind.TripleTriadCards => 62,
        CollectionKind.Bardings => 49,
        _ => 0,
    };

    private void DrawDetails()
    {
        var snapshot = Plugin.P!.Query.Current;
        var sources = Plugin.P!.Collections.Sources;
        detailKind = Math.Clamp(detailKind, 0, sources.Length - 1);

        var allCharacters = T("AllCharacters");
        ImGui.SetNextItemWidth(Fit.Combo(220, rows.Select(r => r.Name).Append(allCharacters)));
        using (var combo = ImRaii.Combo("##mvCollectionOwner", snapshot.Find(detailOwner) is { } selected ? Names.Owner(snapshot, selected) : allCharacters))
        {
            if (combo)
            {
                ComboSearch.Draw();
                if (ImGui.Selectable(allCharacters, detailOwner == 0))
                    detailOwner = 0;
                foreach (var row in rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase))
                    if (ComboSearch.Matches(row.Name) && ImGui.Selectable($"{row.Name}##{row.Id}", detailOwner == row.Id))
                        detailOwner = row.Id;
            }
        }

        ImGui.SameLine();
        Choice("##mvCollectionFilter", [T("ShowAll"), T("ShowOwned"), T("ShowMissing")], ref filter);
        ImGui.SameLine();
        Choice("##mvCollectionMarket", [T("MarketAny"), T("Marketable"), T("NotMarketable")], ref market);
        ImGui.SameLine();
        Widgets.SearchField("##mvCollectionSearch", ref search, T("SearchHint"), Widgets.Px(220));
        if (sources[detailKind].Kind == CollectionKind.TripleTriadCards)
        {
            ImGui.SameLine();
            Widgets.Checkbox(T("CardArt") + "##mvCardArt", ref cardArt);
        }

        if (KnightshopperIpc.CanOpenImportPreview)
        {
            ImGui.SameLine();
            DrawShopButton(sources[detailKind]);
        }

        using (var kinds = ImRaii.TabBar("##mvCollectionKinds"))
        {
            if (kinds)
                for (var i = 0; i < sources.Length; i++)
                {
                    var flags = selectKind && i == detailKind ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
                    if (!ImGui.BeginTabItem($"{T(sources[i].Kind.ToString())}##mvKind{i}", flags))
                        continue;
                    if (!selectKind)
                        detailKind = i;
                    ImGui.EndTabItem();
                }
        }

        selectKind = false;

        RefreshDetails(snapshot, sources[detailKind]);
        Widgets.TextMuted(string.Format(T(detailOwner == 0 ? "OwnedByAny" : "OwnedCount"), ownedCount, totalCount));
        DrawGrid(snapshot);
    }

    private void DrawShopButton(CollectionSource source)
    {
        var tooltip = detailOwner == 0 ? T("ShopSelect") : toBuy is null ? T("SourcesLoading") : toBuy.Length == 0 ? T("ShopNothing") : string.Format(T("ShopTooltip"), toBuy.Length);
        if (!Widgets.Button(T("Shop") + "##mvShop", icon: FontAwesomeIcon.ShoppingCart, enabled: toBuy is { Length: > 0 }, tooltip: tooltip))
            return;
        KnightshopperIpc.OpenImportPreviewAsync($"MogVault {T(source.Kind.ToString())}", toBuy![..Math.Min(toBuy.Length, MaxShopRows)])
                        .ContinueWith(t =>
                        {
                            var message = t.IsCompletedSuccessfully ? t.Result.Result == 0 ? null : t.Result.Message : t.Exception?.GetBaseException().Message;
                            if (message is not null)
                                UnderlingsSvc.NotificationManager.AddNotification(new Notification { Title = Plugin.Name, Content = message, Type = NotificationType.Warning });
                        });
    }

    private static void Choice(string id, string[] options, ref int selected)
    {
        ImGui.SetNextItemWidth(Fit.Combo(130, options));
        using var combo = ImRaii.Combo(id, options[selected]);
        if (!combo)
            return;
        for (var i = 0; i < options.Length; i++)
            if (ImGui.Selectable(options[i], selected == i))
                selected = i;
    }

    private void RefreshDetails(Snapshot snapshot, CollectionSource source)
    {
        var sold = Plugin.P!.CollectionSources.Sold();
        var state = (Names.Key(snapshot), detailOwner, source.Kind, filter, market, search, sold is null);
        if (state.Equals(detailState))
            return;
        detailState = state;

        holders = [.. snapshot.Characters.Where(c => c.Kind == OwnerKind.Character && c.Collections is not null && (detailOwner == 0 || c.Id == detailOwner))];
        var sets = holders.Select(c => c.Collections!.Get(source.Kind)).ToArray();
        var entries = source.Entries.Value;
        var list = new List<(CollectionEntry, int)>(entries.Length);
        var buy = new List<(uint, uint)>();
        ownedCount = 0;
        totalCount = entries.Length;
        foreach (var entry in entries)
        {
            var owners = sets.Count(s => s is not null && s.Has(entry.RowId));
            if (owners > 0)
                ownedCount++;
            if (detailOwner != 0 && holders.Length == 1 && owners == 0 && sold is not null && Array.Find(Plugin.P!.Collections.ItemsFor(source.Kind, entry.RowId), sold.Contains) is var item and not 0)
                buy.Add((item, 1));
            if (filter == 1 && owners == 0 || filter == 2 && owners == holders.Length)
                continue;
            if (market == 1 && !entry.Marketable || market == 2 && entry.Marketable)
                continue;
            if (search.Length > 0 && !entry.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
                continue;
            list.Add((entry, owners));
        }

        shown = [.. list];
        toBuy = sold is null ? null : [.. buy];
    }

    private void DrawGrid(Snapshot snapshot)
    {
        var art = cardArt && Plugin.P!.Collections.Sources[detailKind].Kind == CollectionKind.TripleTriadCards;
        IconGrid.Draw("##mvCollectionGrid", shown.Length,
            i => new IconCell(art ? CardArtIcon + shown[i].Entry.RowId : shown[i].Entry.IconId, shown[i].Owners == 0, detailOwner == 0 && shown[i].Owners > 0 ? shown[i].Owners.ToString() : null),
            i => DrawTooltip(snapshot, shown[i].Entry, shown[i].Owners));
    }

    private void DrawTooltip(Snapshot snapshot, CollectionEntry entry, int owners)
    {
        void Details()
        {
            ImGui.TextUnformatted(entry.Name);
            var kind = Plugin.P!.Collections.Sources[detailKind].Kind;
            if (detailOwner != 0)
            {
                Widgets.TextColored(owners > 0 ? V2Palette.Success : V2Palette.TextMuted, T(owners > 0 ? "Owned" : "Missing"));
            }
            else
            {
                Widgets.TextMuted(string.Format(T("OwnedBy"), owners, holders.Length));
                var names = holders.Where(c => c.Collections!.Get(kind)?.Has(entry.RowId) == true)
                                   .Select(c => Names.Owner(snapshot, c))
                                   .Order(StringComparer.CurrentCultureIgnoreCase)
                                   .ToArray();
                foreach (var name in names.Take(MaxOwnersInTooltip))
                    ImGui.TextUnformatted(name);
                if (names.Length > MaxOwnersInTooltip)
                    Widgets.TextMuted(string.Format(T("More"), names.Length - MaxOwnersInTooltip));
            }

            DrawSources(kind, entry.RowId);
        }

        if (entry.ItemId != 0)
        {
            GameItemTooltip.ShowOnHover(entry.ItemId, Details);
            return;
        }

        ImGui.BeginTooltip();
        Details();
        ImGui.EndTooltip();
    }

    private void DrawSources(CollectionKind kind, uint rowId)
    {
        var lines = Plugin.P!.CollectionSources.For(kind, rowId);
        if (lines is { Length: 0 })
            return;
        ImGui.Separator();
        if (lines is null)
        {
            Widgets.TextMuted(T("SourcesLoading"));
            return;
        }

        Widgets.TextMuted(T("Sources"));
        foreach (var line in lines.Take(MaxSourcesInTooltip))
            ImGui.TextUnformatted(line);
        if (lines.Length > MaxSourcesInTooltip)
            Widgets.TextMuted(string.Format(T("More"), lines.Length - MaxSourcesInTooltip));
    }

    private void Refresh()
    {
        var snapshot = Plugin.P!.Query.Current;
        if (Names.Key(snapshot) == rowsKey)
            return;
        rowsKey = Names.Key(snapshot);
        var sources = Plugin.P!.Collections.Sources;
        rows = snapshot.Characters
            .Where(c => c.Kind == OwnerKind.Character && c.Collections is not null)
            .Select(c => (Name: Names.Owner(snapshot, c), c.Id, sources.Select(s => c.Collections!.Get(s.Kind) is { } set ? s.RowIds.Count(set.Has) : 0).ToArray()))
            .ToArray();
        sortDirty = true;
    }
}
