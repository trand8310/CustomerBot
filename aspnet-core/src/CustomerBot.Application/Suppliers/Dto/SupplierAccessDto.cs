namespace CustomerBot.Suppliers.Dto;

public class SupplierAccessDto
{
    public int SupplierId { get; set; }
    public string SupplierName { get; set; }
    public bool IsManager { get; set; }
    public string PrimaryUserName { get; set; }
    public bool CanQuote { get; set; }
}
