using WislandUI.Application.UseCases;
using WislandUI.Domain.Widgets;

namespace WislandUI.Core.Tests.Architecture;

public sealed class DependencyTests
{
    [Fact]
    public void DomainHasNoWislandUiProjectDependencies()
    {
        var references = typeof(WidgetInstance).Assembly.GetReferencedAssemblies();

        Assert.DoesNotContain(references, reference =>
            reference.Name?.StartsWith("WislandUI.", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void ApplicationOnlyDependsOnDomainWithinWislandUi()
    {
        var references = typeof(WidgetLayoutService).Assembly.GetReferencedAssemblies();

        var internalReferences = references
            .Where(reference => reference.Name?.StartsWith("WislandUI.", StringComparison.Ordinal) == true)
            .Select(reference => reference.Name)
            .ToArray();

        Assert.Equal(new[] { "WislandUI.Domain" }, internalReferences);
    }
}
