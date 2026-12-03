using System.Threading.Tasks;

namespace CustomerBot.Net.Sms;

public interface ISmsSender
{
    Task SendAsync(string number, string message);
}

