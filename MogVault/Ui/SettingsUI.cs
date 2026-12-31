using Dalamud.Bindings.ImGui;
using System.Numerics;
using System.Globalization;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface;
using Lumina.Excel.Sheets;
using Underlings.Modules;
using Underlings.Ui.V2;
using UnderlingsSvc = Underlings.Svc;

namespace MogVault.Ui;

[Module]
internal sealed class SettingsUI : ModuleUI
{
    private const uint TooltipColorRow = 3;

    public override string Name => "Settings";
    public override Enum Category => MogVaultCategory.Settings;
    public override FontAwesomeIcon Icon => FontAwesomeIcon.Cog;

    private static Vector4 DefaultTooltipColor =>
        UnderlingsSvc.Data.GetExcelSheet<UIColor>().GetRowOrDefault(TooltipColorRow) is { } row
            ? new Vector4(row.Dark >> 24 & 0xFF, row.Dark >> 16 & 0xFF, row.Dark >> 8 & 0xFF, 0xFF) / 0xFF
            : Vector4.One;

    private static string LanguageName(string code)
    {
        try
        {
            var tag = code.Replace('_', '-');
            return CultureInfo.GetCultureInfo(tag == "zh" ? "zh-Hans" : tag).NativeName;
        }
        catch (CultureNotFoundException)
        {
            return code;
        }
    }

    private void DrawLanguage(Plugin plugin)
    {
        var current = plugin.Config.Language == null ? null : plugin.ActiveLanguage;
        var automatic = T("FollowDalamud");
        ImGui.SetNextItemWidth(-1);
        using var combo = ImRaii.Combo("##mvLanguage", current == null ? automatic : LanguageName(current));
        if (!combo)
            return;

        if (ImGui.Selectable(automatic, current == null))
            plugin.SetLanguage(null);
        foreach (var code in plugin.Languages)
            if (ImGui.Selectable($"{LanguageName(code)}##{code}", current == code))
                plugin.SetLanguage(code);
    }

    public override void Draw()
    {
        var plugin = Plugin.P!;
        Widgets.Card(T("Display"), () =>
        {
            Widgets.FieldRow(T("Language"), () => DrawLanguage(plugin), 220f, T("LanguageHint"));

            Widgets.FieldRow(T("StaleDays"), () =>
            {
                var days = plugin.Config.StaleDays;
                if (Widgets.Stepper("##mvStaleDays", ref days, 1, 365))
                {
                    plugin.Config.StaleDays = days;
                    plugin.SaveConfig();
                }
            }, 140f, T("StaleDaysHint"));

            Widgets.FieldRow(T("ItemTooltips"), () =>
            {
                var on = plugin.Config.ItemTooltips;
                if (Widgets.Switch("##mvItemTooltips", ref on))
                {
                    plugin.Config.ItemTooltips = on;
                    plugin.SaveConfig();
                }
            }, 140f, T("ItemTooltipsHint"));

            if (plugin.Config.ItemTooltips)
            {
                Widgets.FieldRow(T("TooltipOnlyCurrent"), () =>
                {
                    var only = plugin.Config.TooltipOnlyCurrent;
                    if (Widgets.Switch("##mvTooltipOnlyCurrent", ref only))
                    {
                        plugin.Config.TooltipOnlyCurrent = only;
                        plugin.SaveConfig();
                    }
                }, 140f, T("TooltipOnlyCurrentHint"));

                Widgets.FieldRow(T("TooltipMarket"), () =>
                {
                    var market = plugin.Config.TooltipMarket;
                    if (Widgets.Switch("##mvTooltipMarket", ref market))
                    {
                        plugin.Config.TooltipMarket = market;
                        plugin.SaveConfig();
                    }
                }, 140f, T("TooltipMarketHint"));

                Widgets.FieldRow(T("TooltipColor"), () =>
                {
                    var color = plugin.Config.TooltipColor ?? DefaultTooltipColor;
                    if (ImGui.ColorEdit4("##mvTooltipColor", ref color, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoAlpha))
                    {
                        plugin.Config.TooltipColor = color with { W = 1 };
                        plugin.SaveConfig();
                    }

                    if (plugin.Config.TooltipColor is null)
                        return;
                    ImGui.SameLine();
                    if (Widgets.Button(T("TooltipColorReset") + "##mvTooltipColorReset"))
                    {
                        plugin.Config.TooltipColor = null;
                        plugin.SaveConfig();
                    }
                }, 140f, T("TooltipColorHint"));
            }

            Widgets.FieldRow(T("HideNames"), () =>
            {
                var hide = plugin.Config.HideNames;
                if (Widgets.Switch("##mvHideNames", ref hide))
                {
                    plugin.Config.HideNames = hide;
                    plugin.SaveConfig();
                }
            }, 140f, T("HideNamesHint"));

            Widgets.FieldRow(T("HideTooltipNames"), () =>
            {
                var hide = plugin.Config.HideTooltipNames;
                if (Widgets.Switch("##mvHideTooltipNames", ref hide))
                {
                    plugin.Config.HideTooltipNames = hide;
                    plugin.SaveConfig();
                }
            }, 140f, T("HideTooltipNamesHint"));

            if (!plugin.Config.HideNames && !plugin.Config.HideTooltipNames)
                return;
            Widgets.FieldRow(T("NewNames"), () =>
            {
                if (Widgets.Button(T("NewNames") + "##mvNewNames"))
                {
                    plugin.Config.NameSeed = (ulong)Random.Shared.NextInt64(1, long.MaxValue);
                    plugin.SaveConfig();
                }
            }, 140f, T("NewNamesHint"));
        });

        Widgets.Card(T("Cleanup"), () =>
        {
            Widgets.FieldRow(T("ForgetFreeCompanyDays"), () =>
            {
                var days = plugin.Config.ForgetFreeCompanyDays;
                if (Widgets.Stepper("##mvForgetFcDays", ref days, 0, 3650))
                {
                    plugin.Config.ForgetFreeCompanyDays = days;
                    plugin.SaveConfig();
                }
            }, 140f, T("ForgetFreeCompanyDaysHint"));

            Widgets.FieldRow(T("ResetData"), () =>
            {
                var io = ImGui.GetIO();
                if (Widgets.Button(T("ResetDataButton") + "##mvResetData", ButtonKind.Danger, FontAwesomeIcon.Trash, enabled: io.KeyCtrl && io.KeyShift,
                        tooltip: T("ResetDataTooltip")))
                    plugin.ResetData();
            }, 140f, T("ResetDataHint"));
        });

        Widgets.Card(T("Ignored"), () =>
        {
            if (plugin.Config.IgnoredFreeCompanies.Count == 0)
                Widgets.TextMuted(T("IgnoredEmpty"), true);
            foreach (var (id, label) in plugin.Config.IgnoredFreeCompanies.ToArray())
                Widgets.FieldRow(Names.Hidden ? NameGenerator.Next(plugin.Config.NameSeed, id, NameGenerator.Style.Company, []) : label, () =>
                {
                    if (Widgets.Button(T("Unignore") + $"##mvUnignore{id}", tooltip: T("UnignoreTooltip")))
                        plugin.UnignoreFreeCompany(id);
                }, 140f);
        });

        Widgets.Card(T("Backup"), () =>
        {
            Widgets.FieldRow(T("Backups"), () =>
            {
                var on = plugin.Config.Backups;
                if (Widgets.Switch("##mvBackups", ref on))
                {
                    plugin.Config.Backups = on;
                    plugin.SaveConfig();
                }
            }, 140f, T("BackupsHint"));

            if (!plugin.Config.Backups)
                return;
            Widgets.FieldRow(T("BackupDays"), () =>
            {
                var days = plugin.Config.BackupDays;
                if (Widgets.Stepper("##mvBackupDays", ref days, 1, 30))
                {
                    plugin.Config.BackupDays = days;
                    plugin.SaveConfig();
                }
            }, 140f, T("BackupDaysHint"));
        });
    }
}

