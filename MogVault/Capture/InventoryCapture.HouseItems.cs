using FFXIVClientStructs.FFXIV.Client.Game;
using MogVault.Store;

namespace MogVault.Capture;

internal sealed partial class InventoryCapture
{
    private static readonly InventoryType[] HouseTypes =
    [
        InventoryType.HousingExteriorAppearance, InventoryType.HousingExteriorPlacedItems, InventoryType.HousingExteriorPlacedItems2,
        InventoryType.HousingExteriorStoreroom, InventoryType.HousingExteriorStoreroom2,
        InventoryType.HousingInteriorAppearance,
        InventoryType.HousingInteriorPlacedItems1, InventoryType.HousingInteriorPlacedItems2, InventoryType.HousingInteriorPlacedItems3,
        InventoryType.HousingInteriorPlacedItems4, InventoryType.HousingInteriorPlacedItems5, InventoryType.HousingInteriorPlacedItems6,
        InventoryType.HousingInteriorPlacedItems7, InventoryType.HousingInteriorPlacedItems8, InventoryType.HousingInteriorPlacedItems9,
        InventoryType.HousingInteriorPlacedItems10, InventoryType.HousingInteriorPlacedItems11, InventoryType.HousingInteriorPlacedItems12,
        InventoryType.HousingInteriorStoreroom1, InventoryType.HousingInteriorStoreroom2, InventoryType.HousingInteriorStoreroom3,
        InventoryType.HousingInteriorStoreroom4, InventoryType.HousingInteriorStoreroom5, InventoryType.HousingInteriorStoreroom6,
        InventoryType.HousingInteriorStoreroom7, InventoryType.HousingInteriorStoreroom8, InventoryType.HousingInteriorStoreroom9,
        InventoryType.HousingInteriorStoreroom10, InventoryType.HousingInteriorStoreroom11,
    ];

    private const int ExteriorTypes = 5;
    private const ulong WardMask = 0xFFFF_FFFF_003F_0000;
    private static readonly HouseType[] PersonalHouses = [HouseType.PersonalEstate, HouseType.PrivateChambers, HouseType.Apartment];
    private static readonly HouseType[] Estates = [HouseType.PersonalEstate, HouseType.FreeCompanyEstate];

    private readonly ulong[] housePrints = new ulong[HouseTypes.Length];
    private readonly long[] houseChangedAt = new long[HouseTypes.Length];
    private readonly long[] houseSavedAt = new long[HouseTypes.Length];
    private ulong? houseAt;
    private long houseLeftAt = -1;

    private void TrackHouseItems(long now)
    {
        var house = HouseAt();
        if (house != houseAt)
        {
            if (house == 0 || houseAt is { } last && last != 0)
                houseLeftAt = now;
            houseAt = house;
        }

        var pending = false;
        for (var i = 0; i < HouseTypes.Length; i++)
        {
            var print = Fingerprint(HouseTypes[i]);
            if (print != housePrints[i])
            {
                housePrints[i] = print;
                houseChangedAt[i] = now;
            }

            pending |= Unsaved(i);
        }

        if (!pending || house == 0 || HouseOwner(house) is not { } found)
            return;
        for (var i = 0; i < HouseTypes.Length; i++)
            if (Unsaved(i) && (i < ExteriorTypes && !found.Exterior || CaptureOne(found.Owner, null, HouseTypes[i], house)))
                houseSavedAt[i] = now;
    }

    private bool Unsaved(int i) => housePrints[i] != 0 && houseChangedAt[i] > houseLeftAt && houseChangedAt[i] > houseSavedAt[i];

    private (OwnerInfo Owner, bool Exterior)? HouseOwner(ulong house)
    {
        foreach (var type in PersonalHouses)
            if (HousingManager.GetOwnedHouseId((EstateType)type) == house)
                return Player() is { } player ? (player, type == HouseType.PersonalEstate) : null;
        return HousingManager.GetOwnedHouseId(EstateType.FreeCompanyEstate) == house && FreeCompany() is { } fc ? (fc, true) : null;
    }

    private static unsafe ulong HouseAt()
    {
        var housing = HousingManager.Instance();
        if (housing == null)
            return 0;
        if (housing->IndoorTerritory != null)
            return housing->IndoorTerritory->HouseId;
        if (housing->OutdoorTerritory == null)
            return 0;

        var ward = housing->OutdoorTerritory->HouseId.Id & WardMask;
        var found = 0UL;
        foreach (var type in Estates)
        {
            var id = HousingManager.GetOwnedHouseId((EstateType)type).Id;
            if (id == ulong.MaxValue || (id & WardMask) != ward)
                continue;
            if (found != 0)
                return ward;
            found = id;
        }

        return found != 0 ? found : ward;
    }

    private static unsafe ulong Fingerprint(InventoryType type)
    {
        var manager = InventoryManager.Instance();
        if (manager == null)
            return 0;
        var container = manager->GetInventoryContainer(type);
        if (container == null || !container->IsLoaded || container->Items == null || container->Size <= 0)
            return 0;

        var hash = new HashCode();
        var any = false;
        for (var i = 0; i < container->Size; i++)
        {
            ref var item = ref container->Items[i];
            any |= item.ItemId != 0;
            hash.Add(item.ItemId);
            hash.Add(item.Quantity);
            hash.Add(item.Flags);
        }

        return any ? 1UL << 32 | (uint)hash.ToHashCode() : 0;
    }
}
