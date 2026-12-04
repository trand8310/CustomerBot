using Abp.Dependency;

namespace CustomerBot.Web.Xss;

public interface IHtmlSanitizer : ITransientDependency
{
    string Sanitize(string html);
}

