using System.Runtime.CompilerServices;
using SailNexus.Data.Encryption;

namespace SailNexus.Tests.Unit;

internal static class ModuleInit
{
    [ModuleInitializer]
    public static void Initialize()
    {
        FieldEncryption.InitializeForTests();
    }
}
