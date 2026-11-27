using System.Reflection;

namespace Videomatic.Application;

/// <summary>Where the handlers and validators are looked for.</summary>
public static class ApplicationAssembly
{
    public static Assembly Instance => typeof(ApplicationAssembly).Assembly;
}
