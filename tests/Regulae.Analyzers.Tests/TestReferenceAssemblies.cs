namespace Regulae.Analyzers.Tests
{
    using System.IO;
    using Microsoft.CodeAnalysis.Testing;

    internal static class TestReferenceAssemblies
    {
        public static ReferenceAssemblies Net100 { get; } = new ReferenceAssemblies(
            "net10.0",
            new PackageIdentity("Microsoft.NETCore.App.Ref", "10.0.0"),
            Path.Combine("ref", "net10.0"));
    }
}
