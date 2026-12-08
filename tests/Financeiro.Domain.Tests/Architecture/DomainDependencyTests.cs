using System.Xml.Linq;

namespace Financeiro.Domain.Tests.Architecture;

public class DomainDependencyTests
{
    [Fact]
    public void T01_DomainProject_HasNoProjectReference()
    {
        var csproj = Path.Combine(FindSolutionDirectory(), "src", "Financeiro.Domain", "Financeiro.Domain.csproj");

        var projectReferences = XDocument.Load(csproj).Descendants("ProjectReference");

        Assert.Empty(projectReferences);
    }

    private static string FindSolutionDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Financeiro.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Financeiro.slnx não encontrado.");
    }
}
