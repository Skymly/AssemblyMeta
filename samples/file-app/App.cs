#:package AssemblyMeta.Project@1.2.1
#:property PublishAot=false
#:property BannerTitle=from-file
#:property ProjectProperty=BannerTitle
#:property EnableSourceControlManagerQueries=false
#:property RootNamespace=App

using App;

var actual = AssemblyMeta.Project.BannerTitle;
var ns = typeof(AssemblyMeta).Namespace;
Console.WriteLine(actual);
if (ns != "App" || !string.Equals(actual, "from-file", StringComparison.Ordinal))
{
    Console.Error.WriteLine($"namespace='{ns}' value='{actual}'");
    return 1;
}

return 0;
