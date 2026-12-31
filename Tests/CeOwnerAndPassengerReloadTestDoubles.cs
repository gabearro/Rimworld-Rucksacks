using System.Reflection;

namespace HarmonyLib
{
    public static class AccessTools
    {
        public static Func<string, Type> ResolveType = name => name == "CombatExtended.CompAmmoUser" ? typeof(CombatExtended.CompAmmoUser) : null;
        public static Type TypeByName(string name) => ResolveType(name);
        public static MethodInfo PropertyGetter(Type type, string property) =>
            type.GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true);
    }
}
