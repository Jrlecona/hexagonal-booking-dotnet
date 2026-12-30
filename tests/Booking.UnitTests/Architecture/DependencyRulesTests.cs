using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Booking.Application.Rooms.CreateRoom;
using Booking.Domain.Rooms;

namespace Booking.UnitTests.Architecture;

public sealed class DependencyRulesTests
{
    [Theory]
    [InlineData("src", "Booking.Domain", "")]
    [InlineData("src", "Booking.Application", "Booking.Domain")]
    [InlineData("src", "Booking.Infrastructure", "Booking.Application,Booking.Domain")]
    [InlineData("src", "Booking.Api", "Booking.Application,Booking.Infrastructure")]
    [InlineData("tests", "Booking.UnitTests", "Booking.Domain,Booking.Application")]
    [InlineData("tests", "Booking.IntegrationTests", "Booking.Api,Booking.Infrastructure")]
    public void ProjectReferences_PointOnlyToAllowedProjects(string folder, string project, string allowed)
    {
        var document = XDocument.Load(Path.Combine(Root(), folder, project, project + ".csproj"));
        var references = document.Descendants().Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => Path.GetFileNameWithoutExtension(element.Attribute("Include")!.Value.Replace('\\', '/')));

        Assert.Equal(allowed.Split(',', StringSplitOptions.RemoveEmptyEntries).Order(), references.Order());
    }

    [Theory]
    [InlineData("Booking.Domain")]
    [InlineData("Booking.Application")]
    public void CoreProjects_HaveNoFrameworkOrPackageReferences(string project)
    {
        var document = XDocument.Load(Path.Combine(Root(), "src", project, project + ".csproj"));
        Assert.DoesNotContain(document.Descendants(), element => element.Name.LocalName is "PackageReference" or "FrameworkReference");
    }

    [Fact]
    public void CoreAssemblies_ReferenceOnlyBclAndTheInnerDomain()
    {
        Assembly[] assemblies = [typeof(Room).Assembly, typeof(CreateRoomHandler).Assembly];
        foreach (var assembly in assemblies)
        {
            Assert.All(assembly.GetReferencedAssemblies(), reference => Assert.True(
                reference.Name!.StartsWith("System.", StringComparison.Ordinal)
                || reference.Name is "System" or "netstandard" or "mscorlib" or "Microsoft.CSharp"
                || (assembly == typeof(CreateRoomHandler).Assembly && reference.Name == "Booking.Domain"),
                $"Unexpected core dependency: {assembly.GetName().Name} -> {reference.Name}"));
        }
    }

    [Fact]
    public void HttpAdapters_DoNotUsePersistenceTypesOrServiceLocation()
    {
        foreach (string file in Directory.EnumerateFiles(Path.Combine(Root(), "src", "Booking.Api"), "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(Root(), file).Replace('\\', '/');
            if (relative.Contains("/obj/", StringComparison.Ordinal) || relative.Contains("/bin/", StringComparison.Ordinal))
            {
                continue;
            }

            string source = File.ReadAllText(file);
            Assert.False(Regex.IsMatch(source, @"^\s*using\s+Microsoft\.(EntityFrameworkCore|Data\.Sqlite)", RegexOptions.Multiline), relative);
            Assert.DoesNotContain("GetRequiredService", source);
            Assert.DoesNotContain("GetService<", source);
            if (!relative.Contains("/Composition/", StringComparison.Ordinal))
            {
                Assert.False(Regex.IsMatch(source, @"^\s*using\s+Booking\.Infrastructure", RegexOptions.Multiline), relative);
            }
        }
    }

    [Fact]
    public void Solution_ContainsEveryProjectOnce()
    {
        string root = Root();
        var solution = XDocument.Load(Path.Combine(root, "HexagonalBooking.slnx"));
        var actual = solution.Descendants("Project").Select(project => project.Attribute("Path")!.Value.Replace('\\', '/')).ToArray();
        var expected = new[] { "src", "tests" }.SelectMany(folder =>
            Directory.EnumerateFiles(Path.Combine(root, folder), "*.csproj", SearchOption.AllDirectories))
            .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'));
        Assert.Equal(expected.Order(), actual.Order());
        Assert.Equal(actual.Length, actual.Distinct().Count());
    }

    private static string Root()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "HexagonalBooking.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Tests require the repository source tree.");
    }
}
