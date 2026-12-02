namespace CustomerBot.Users.Dto;

public class UserSupplierAccountDto
{
    public int SupplierId { get; set; }
    public string SupplierName { get; set; }
    public bool IsPrimary { get; set; }
    public string PrimaryUserName { get; set; }
}
