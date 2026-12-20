using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Lumina.Excel.Sheets;
using MogVault.Contract;
using MogVault.Store;
using Underlings.Modules;
using Underlings.Ui.V2;
using UnderlingsSvc = Underlings.Svc;

namespace MogVault.Ui;

[Module]
internal sealed class CurrenciesUI : ModuleUI
{
    private const int MaxCurrencies = 63;

    private static readonly Lazy<HashSet<uint>> TribeCurrencies = new(() => [.. UnderlingsSvc.Data.GetExcelSheet<BeastTribe>().Select(t => t.CurrencyItem.RowId).Where(id => id != 0)]);

    private long rowsKey = -1;
    private Currency[] currencies = [];
    private (string Name, long[] Amounts, bool Mine)[] rows = [];
    private bool sortDirty;

    public override string Name => "Currencies";
    public override Enum Category => MogVaultCategory.Characters;
    public override FontAwesomeIcon Icon => FontAwesomeIcon.Coins;

    public override void Draw()
    {
        Refresh();
        if (rows.Length == 0)
        {
            Widgets.TextMuted(T("Empty"), true);
            return;
        }

        using var table = ImRaii.Table("##mvCurrenciesTable", currencies.Length + 1,
                                       ImGuiTableFlags.ScrollX | ImGuiTableFlags.ScrollY | ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingFixedFit | Columns.TableFlags | ImGuiTableFlags.SortTristate,
                                       new System.Numerics.Vector2(0, ImGui.GetContentRegionAvail().Y));
        if (!table)
            return;

        ImGui.TableSetupScrollFreeze(1, 1);
        ImGui.TableSetupColumn(T("Character"), Columns.Pinned);
        foreach (var currency in currencies)
            Columns.Icon(currency.Name, currency.IconId, currency.ItemId == 1 ? "999,999,999" : "9,999,999",
                ImGuiTableColumnFlags.PreferSortDescending | (currency.Held ? ImGuiTableColumnFlags.None : ImGuiTableColumnFlags.Disabled) | (TribeCurrencies.Value.Contains(currency.ItemId) ? ImGuiTableColumnFlags.DefaultHide : ImGuiTableColumnFlags.None),
                compact: true);
        Columns.HeadersRow();
        TableSort.Apply(ref rows, ref sortDirty, r => r.Mine, (r, column) => column == 0 ? r.Name : r.Amounts[column - 1]);

        foreach (var (name, amounts, _) in rows)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(name);
            foreach (var amount in amounts)
            {
                ImGui.TableNextColumn();
                if (amount > 0)
                    ImGui.TextUnformatted(amount.ToString("N0"));
            }
        }
    }

    private void Refresh()
    {
        var snapshot = Plugin.P!.Query.Current;
        if (Names.Key(snapshot) == rowsKey)
            return;
        rowsKey = Names.Key(snapshot);
        var me = Plugin.P!.CurrentCharacterId;

        var holders = snapshot.Characters
            .Where(c => c.Kind == OwnerKind.Character)
            .Select(c => (Name: Names.Owner(snapshot, c), Wallets: c.Containers.Where(w => w.Type == ContainerType.Currency).ToArray(), Mine: c.Id == me))
            .Where(x => x.Wallets.Length > 0)
            .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        var held = holders.SelectMany(h => h.Wallets.SelectMany(w => w.Stacks.Select(s => s.ItemId))).ToHashSet();
        var columns = Plugin.P!.Config.CurrencyColumns;
        var added = held.Order().Concat(TribeCurrencies.Value.Order()).Except(columns).Take(MaxCurrencies - columns.Count).ToArray();
        if (held.Count > 0 && added.Length > 0)
        {
            columns.AddRange(added);
            Plugin.P!.SaveConfig();
        }

        currencies = [.. columns.Select(id => new Currency(id, GameText.Item(id), GameText.ItemIcon(id), held.Contains(id)))];
        rows = holders.Select(h =>
        {
            var amounts = new long[columns.Count];
            foreach (var wallet in h.Wallets)
                foreach (var stack in wallet.Stacks)
                    if (columns.IndexOf(stack.ItemId) is >= 0 and var column)
                        amounts[column] += wallet.QuantityOf(stack);
            return (h.Name, amounts, h.Mine);
        }).ToArray();
        sortDirty = true;
    }

    private sealed record Currency(uint ItemId, string Name, uint IconId, bool Held);
}

