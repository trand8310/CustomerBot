using System.Globalization;

namespace CustomerBot.Localization;

public interface IApplicationCulturesProvider
{
    CultureInfo[] GetAllCultures();
}

