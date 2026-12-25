using System;
using System.Linq;
using System.Reflection;

namespace ScreenTranslate.Tests
{
    public static class Check
    {
        public static void Equal<T>(T expected, T actual, string what = "")
        {
            if (!Equals(expected, actual))
                throw new Exception(what + " expected <" + expected + "> but was <" + actual + ">");
        }

        public static void True(bool condition, string what)
        {
            if (!condition) throw new Exception("expected true: " + what);
        }

        public static void Throws(Action action, string what)
        {
            try { action(); }
            catch (Exception) { return; }
            throw new Exception("expected an exception: " + what);
        }
    }

    public static class TestRunner
    {
        public static int Main()
        {
            int failed = 0, total = 0;
            var tests = Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => t.Name.EndsWith("Tests", StringComparison.Ordinal))
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly));
            foreach (var test in tests)
            {
                total++;
                try { test.Invoke(null, null); }
                catch (TargetInvocationException e)
                {
                    failed++;
                    Console.WriteLine("FAIL " + test.DeclaringType.Name + "." + test.Name + ": " + e.InnerException.Message);
                }
            }
            Console.WriteLine("tests " + total + ", failed " + failed);
            return failed == 0 ? 0 : 1;
        }
    }
}
