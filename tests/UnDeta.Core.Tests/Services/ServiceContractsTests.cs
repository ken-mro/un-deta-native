using System.Reflection;
using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Services;

public class ServiceContractsTests
{
    public static TheoryData<Type> ServiceInterfaces => new()
    {
        typeof(IDialogService),
        typeof(IFileShareService),
        typeof(IFilePickerService),
        typeof(IMotionPreferences),
        typeof(ILauncherService),
        typeof(IAppInfoService),
        typeof(IDaySheetService),
    };

    [Theory]
    [MemberData(nameof(ServiceInterfaces))]
    public void Services_are_public_interfaces_in_core(Type type)
    {
        Assert.True(type.IsInterface);
        Assert.True(type.IsPublic);
        Assert.Equal(typeof(CoreInfo).Assembly, type.Assembly);
        Assert.Equal("UnDeta.Core.Services", type.Namespace);
    }

    [Theory]
    [MemberData(nameof(ServiceInterfaces))]
    public void Async_service_methods_return_tasks(Type type)
    {
        foreach (var method in type.GetMethods())
        {
            if (method.Name.EndsWith("Async", StringComparison.Ordinal))
            {
                Assert.True(typeof(Task).IsAssignableFrom(method.ReturnType), $"{type.Name}.{method.Name}");
            }
        }
    }

    [Fact]
    public void Core_does_not_reference_maui()
    {
        var referenced = typeof(CoreInfo).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "");

        Assert.DoesNotContain(referenced, name => name.StartsWith("Microsoft.Maui", StringComparison.Ordinal));
    }

    [Fact]
    public void Core_has_a_fake_for_every_service_in_the_tests()
    {
        var fakes = typeof(ServiceContractsTests).Assembly.GetTypes()
            .Where(t => t.Namespace == "UnDeta.Core.Tests.Fakes" && t.IsClass && !t.IsAbstract)
            .ToList();
        var services = typeof(CoreInfo).Assembly.GetTypes()
            .Where(t => t.IsInterface && t.IsPublic && t.Namespace == "UnDeta.Core.Services");

        foreach (var service in services)
        {
            Assert.Contains(fakes, f => service.IsAssignableFrom(f));
        }
    }
}
