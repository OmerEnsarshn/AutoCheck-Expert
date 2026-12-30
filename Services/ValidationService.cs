using System.Text.RegularExpressions;
using AutoCheckExpert.Domain;

namespace AutoCheckExpert.Services;

public static partial class ValidationService
{
    public static void ValidateCustomer(Customer c)
    {
        if (string.IsNullOrWhiteSpace(c.Name) || c.Name.Trim().Length < 2)
            throw new ArgumentException("Müşteri ad soyad bilgisi en az 2 karakter olmalıdır.");

        if (string.IsNullOrWhiteSpace(c.Phone) || c.Phone.Trim().Length < 7)
            throw new ArgumentException("Geçerli bir telefon numarası giriniz.");

        if (!string.IsNullOrWhiteSpace(c.Email) && !c.Email.Contains('@'))
            throw new ArgumentException("E-posta adresi geçerli formatta olmalıdır.");
    }

    public static void ValidateVehicle(Vehicle v)
    {
        if (v.CustomerId <= 0)
            throw new ArgumentException("Araç için bir müşteri seçilmelidir.");

        if (string.IsNullOrWhiteSpace(v.Plate) || v.Plate.Trim().Length < 5)
            throw new ArgumentException("Geçerli bir araç plakası giriniz.");

        if (string.IsNullOrWhiteSpace(v.Brand))
            throw new ArgumentException("Araç markası zorunludur.");

        if (string.IsNullOrWhiteSpace(v.Model))
            throw new ArgumentException("Araç modeli zorunludur.");

        var maxYear = DateTime.Now.Year + 1;
        if (v.Year < 1950 || v.Year > maxYear)
            throw new ArgumentException($"Model yılı 1950 ile {maxYear} arasında olmalıdır.");

        if (v.Mileage < 0 || v.Mileage > 5_000_000)
            throw new ArgumentException("Kilometre değeri geçerli aralıkta olmalıdır.");

        if (!string.IsNullOrWhiteSpace(v.Vin) && v.Vin.Trim().Length != 17)
            throw new ArgumentException("Şasi numarası (VIN) girildiyse 17 karakter olmalıdır.");
    }

    public static void ValidateObdCode(ObdCode code)
    {
        if (string.IsNullOrWhiteSpace(code.Code) || !ObdCodeRegex().IsMatch(code.Code.Trim().ToUpperInvariant()))
            throw new ArgumentException("OBD hata kodu geçerli formatta olmalıdır (ör. P0420, C0035, U0100).");

        if (string.IsNullOrWhiteSpace(code.Description))
            throw new ArgumentException("OBD hata kodu açıklaması zorunludur.");
    }

    public static void ValidateFinding(Finding finding)
    {
        if (string.IsNullOrWhiteSpace(finding.Category))
            throw new ArgumentException("Bulgu kategorisi seçilmelidir.");

        if (string.IsNullOrWhiteSpace(finding.RelatedPart))
            throw new ArgumentException("İlgili parça veya sistem belirtilmelidir.");

        if (string.IsNullOrWhiteSpace(finding.Description))
            throw new ArgumentException("Bulgu açıklaması zorunludur.");
    }

    public static void ValidateBusinessProfile(BusinessProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.BusinessName))
            throw new ArgumentException("İşletme adı boş bırakılamaz.");

        if (string.IsNullOrWhiteSpace(profile.ReportTitle))
            throw new ArgumentException("Rapor başlığı boş bırakılamaz.");
    }

    [GeneratedRegex(@"^[PBCU][0-9A-F]{4}$")]
    private static partial Regex ObdCodeRegex();
}
