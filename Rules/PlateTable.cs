namespace WormholeDrive.Rules;

/// <summary>How each plate of a Prototech drive opens, by its model. Written by tools/content/drives/plate_table.py while the content is made: not by hand.</summary>
public static class PlateTable
{
    public static readonly IReadOnlyDictionary<Guid, PlateWay> Ways = new Dictionary<Guid, PlateWay>
    {
        // PrototechMilitary
        [new("d4539363-59e0-573d-a6fc-5f919b076ae3")] = new(0, 0.125, 0.06, -4.2), // JawUp
        [new("e68658ab-ccbe-5835-9355-fc69120bfa42")] = new(0, 0.125, 0.06, 4.2), // JawLow
        [new("50a280e4-e7c9-5d39-adfb-ec0379e2d6fb")] = new(0, 0.16, 0, -3), // FangUp
        [new("897a4aa4-c6e5-53be-b710-7fcf9af45594")] = new(0, 0.16, 0, 3), // FangLow
        [new("cfc8eb14-9388-5441-8f7e-8669b4e11d86")] = new(0, 0.17, -0.05, 0), // BrowUp
        [new("fe6e2217-24df-536f-9a64-4a659532bcb9")] = new(0, 0.17, -0.05, 0), // BrowLow
        [new("7078a4fc-a217-5696-a0d3-446da30ad9ff")] = new(0, 0.16, 0.1, 0), // SlipUp
        [new("23f42714-f147-53c1-8e5a-7ce90bd96e18")] = new(0, 0.16, 0.1, 0), // SlipLow
        [new("883c4b01-de59-56e0-bcdb-102e0ed61b72")] = new(-10, 0, 0, 0), // Corner
        [new("c9e1276e-9662-5d6a-95e7-5c2c39e47852")] = new(8, 0, 0, 0), // HeelUp
        [new("b0b375de-2786-5d88-b84b-e07a540e8240")] = new(5, 0, 0, 0), // Toe
        [new("37a2f11a-a5be-5fd7-aea4-2eae1bbf015f")] = new(8, 0, 0, 0), // HeelLow
        [new("7838b8e7-74bc-5fcd-855d-2f2d97a2bbcf")] = new(4.1, 0, 0, 0), // SpineFront
        [new("06e654ac-dbe1-5544-96bd-4e0751e36f65")] = new(4.1, 0, 0, 0), // SpineMiddle
        [new("d5e000b1-3224-50f5-8fa8-743f80daf0e2")] = new(4.1, 0, 0, 0), // SpineBack
        // PrototechMilitaryBlack
        [new("1c604466-ac12-59b5-8236-53705f337de7")] = new(0, 0.125, 0.06, -4.2), // JawUp
        [new("726e9cb8-5fde-5661-8335-29de209581c9")] = new(0, 0.125, 0.06, 4.2), // JawLow
        [new("a5d90d24-8a44-59f9-a5e4-2dfc64a0b491")] = new(0, 0.16, 0, -3), // FangUp
        [new("df29be5e-88ce-5216-9710-2d55af60e223")] = new(0, 0.16, 0, 3), // FangLow
        [new("bc855cda-4a63-5595-9f01-0f61ffba2390")] = new(0, 0.17, -0.05, 0), // BrowUp
        [new("70f7e771-5de7-5f7c-a90f-242fb796f642")] = new(0, 0.17, -0.05, 0), // BrowLow
        [new("df6db563-4ad2-5dd2-a56f-59f5b61ba975")] = new(0, 0.16, 0.1, 0), // SlipUp
        [new("99a95ef9-cf79-5487-9b84-5ed93963b880")] = new(0, 0.16, 0.1, 0), // SlipLow
        [new("52903b7b-32c7-5b9a-90a8-c7ab088429c6")] = new(-10, 0, 0, 0), // Corner
        [new("0e7fc449-fbf9-5975-b517-89e5d3c2ef7a")] = new(8, 0, 0, 0), // HeelUp
        [new("f1f8167e-35aa-5735-aa61-997a14c52764")] = new(5, 0, 0, 0), // Toe
        [new("2c25039e-52b9-5901-a181-6591a5fe1421")] = new(8, 0, 0, 0), // HeelLow
        [new("6e0308a8-5566-5892-971e-58ac29d5e048")] = new(4.1, 0, 0, 0), // SpineFront
        [new("39c4e0e2-5315-5558-9bd9-65d620d6257b")] = new(4.1, 0, 0, 0), // SpineMiddle
        [new("f7b99713-7183-531e-b30d-2aea229f96dd")] = new(4.1, 0, 0, 0), // SpineBack
    };
}
