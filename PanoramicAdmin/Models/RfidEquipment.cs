namespace PanoramicAdmin.Models;

public sealed record RfidEquipmentGroup(
    string District,
    string EquipClass,
    string Egi,
    int UnitCount);

/// <summary>Satu unit aktif SAP beserta transaksi terakhirnya pada periode yang dipilih.</summary>
public sealed record RfidUnitDetail(
    string District,
    string EquipClass,
    string Egi,
    string UnitNo,
    DateTime? LastRfid,
    DateTime? LastAny,
    string? OtherInputType)
{
    public bool IsDetected => LastRfid is not null;
}
