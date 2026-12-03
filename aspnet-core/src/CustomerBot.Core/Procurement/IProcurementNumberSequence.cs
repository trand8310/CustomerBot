using System.Threading.Tasks;

namespace CustomerBot.Procurement;

public interface IProcurementNumberSequence
{
    Task<int> NextAsync(string series);
}
