using Dalamud.Interface;
using Underlings.Modules;
using Underlings.Ui.V2;

namespace MogVault.Ui;

internal enum MogVaultCategory
{
    Characters,
    Retainers,
    FreeCompany,
    Houses,
    Settings,
}

internal sealed class MogVaultWindow(string version, string iconPath)
    : MainWindow(Plugin.Name, version, CategoryIcons, iconPath, categoryColors: CategoryColors, changelog: Changelog)
{
    private static readonly IReadOnlyList<ChangelogEntry> Changelog =
    [
        new("1.0.0.10",
        [
            "Other plugins can read your houses and when they were last entered",
        ]),
        new("1.0.0.9",
        [
            "Buy missing needs a character selected and only adds the items that character is missing",
            "Character dropdowns have a search field",
            "Adjusted the armoire and glamour dresser to register faster",
        ]),
        new("1.0.0.8",
        [
            "Fixed the armoire and glamour dresser losing items after switching characters. Open them once on each character to correct saved data",
        ]),
        new("1.0.0.7",
        [
            "Drag column headers to reorder them and right click a table to show or hide columns",
            "Added scrips, Centurio Seals, Sacks of Nuts, Bicolor Gemstones, tribal currencies and more. Log in once with each character to save them",
            "Added Show market listings to the tooltip settings and shortened the tooltip header",
            "The armoire updates right away when you store or retrieve items",
        ]),
        new("1.0.0.6",
        [
            "Added Buy missing to collections. It sends missing items sold in shops to Knightshopper",
            "Added Hide names in tooltips, Only this character and Tooltip color to the tooltip settings",
        ]),
        new("1.0.0.5",
        [
            "Added Compact spacing and Use Dalamud theme to the Appearance menu",
        ]),
        new("1.0.0.4",
        [
            "Houses show their interior, exterior and store room items. Open the furnishing list or store room in the housing menu once to save them",
            "Furnishings show up in item search and item tooltips",
        ]),
        new("1.0.0.3",
        [
            "Collections can be filtered by marketable and not marketable",
        ]),
        new("1.0.0.2",
        [
            "Free companies can be ignored with the new block icon in the free company list. Their data is deleted and no longer saved",
            "Ignored free companies are listed in the settings and can be allowed again there",
        ]),
        new("1.0.0.1",
        [
            "Collection tooltips show where to get an item: vendors with location, achievements, quests, recipes, fishing and more",
            "TT cards show their Card List source, orchestrion rolls their category",
            "New \"Card art\" toggle on the TT cards tab",
        ]),
        new("1.0.0.0",
        [
            "First release",
        ]),
    ];

    private static readonly IReadOnlyDictionary<Enum, FontAwesomeIcon> CategoryIcons = new Dictionary<Enum, FontAwesomeIcon>
    {
        [MogVaultCategory.Characters] = FontAwesomeIcon.Users,
        [MogVaultCategory.Retainers] = FontAwesomeIcon.UserTie,
        [MogVaultCategory.FreeCompany] = FontAwesomeIcon.Flag,
        [MogVaultCategory.Houses] = FontAwesomeIcon.Home,
        [MogVaultCategory.Settings] = FontAwesomeIcon.Cog,
    };

    private static readonly IReadOnlyDictionary<Enum, System.Numerics.Vector4> CategoryColors = new Dictionary<Enum, System.Numerics.Vector4>
    {
        [MogVaultCategory.Characters] = V2Palette.Blue,
        [MogVaultCategory.Retainers] = V2Palette.Teal,
        [MogVaultCategory.FreeCompany] = V2Palette.Purple,
        [MogVaultCategory.Houses] = V2Palette.Accent,
        [MogVaultCategory.Settings] = V2Palette.TextSoft,
    };

    protected override bool ShowTaskStatus => false;

    protected override bool OpenSingleFeatureCategories => true;

    protected override bool ShowHomeFilter => false;

    public override void OnClose()
    {
        foreach (var search in ModuleRegistry.Instances.OfType<SearchUI>())
            search.Reset();
    }
}

