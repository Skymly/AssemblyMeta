using System.Globalization;
using System.Resources;
using System.Text;
using Meta = Migration.Generated.AssemblyMeta;

static void Equal<T>(string member, T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{member}: expected '{expected}', got '{actual}'");
}

Equal("Info.Company", "Contoso", Meta.Info.Company);
const int timeout = Meta.Constants.Http.TimeoutSeconds;
Equal("Constants.Http.TimeoutSeconds", 10, timeout);
Equal("Project.Channel", "preview", Meta.Project.Channel);
Equal("Metadata.Region", "EU", Meta.Metadata.Region);
Equal("Git.Commit", "0123456789abcdef0123456789abcdef01234567", Meta.Git.Commit);
Equal("Git.Sha", "012345678", Meta.Git.Sha);
Equal("Git.Branch", "migration", Meta.Git.Branch);

var text = Meta.Resources.Note.Text;
Equal("Resources.Note.Text", "Migration note", text.TrimEnd('\r', '\n'));
Equal("GetBytes", text, Encoding.UTF8.GetString(Meta.Resources.Note.GetBytes()));
using var stream = Meta.Resources.Note.GetStream();
using var reader = new StreamReader(stream);
Equal("GetStream", text, reader.ReadToEnd());

CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr");
const string pattern = Meta.Strings.User.Welcome;
Equal("neutral template", "Hello {0}", pattern);
Equal("formatted", "Hello Ada", string.Format(CultureInfo.InvariantCulture, pattern, "Ada"));
var resources = new ResourceManager("Migration.Strings", typeof(Meta).Assembly);
var localized = resources.GetString("User_Welcome") ?? throw new MissingManifestResourceException();
Equal("satellite", "Bonjour Ada", string.Format(CultureInfo.CurrentCulture, localized, "Ada"));
Console.WriteLine("PASS Migration: 7 modules | Hello Ada | Bonjour Ada");
