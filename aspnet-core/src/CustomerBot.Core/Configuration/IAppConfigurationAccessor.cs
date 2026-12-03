using Microsoft.Extensions.Configuration;

namespace CustomerBot.Configuration;

public interface IAppConfigurationAccessor
{
    IConfigurationRoot Configuration { get; }
}

