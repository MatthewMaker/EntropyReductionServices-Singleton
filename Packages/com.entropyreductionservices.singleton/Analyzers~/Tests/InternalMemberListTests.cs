using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using EntropyReductionServices.Analyzers;

namespace ERS.Singleton.Analyzers.Tests
{
    /// <summary>
    /// Pins ERS0013's list of internal member names to the runtime source it describes.
    ///
    /// The list has to be written out: a consuming compilation imports only the public surface of
    /// a referenced assembly, so the analyzer cannot read private names off the symbols in the
    /// place it matters. The stubs the rule tests compile against are source, where it could,
    /// which is exactly why those tests would not notice a stale list. This reads the real
    /// Runtime/MonoBehaviourSingleton.cs instead, syntax only, so no Unity reference is needed.
    /// </summary>
    [TestFixture]
    public class InternalMemberListTests
    {
        private static readonly string[] PackageTypes = { "MonoBehaviourSingleton", "SingletonRuntime" };

        /// <summary>Reads one [AssemblyMetadata] value injected by the test csproj.</summary>
        private static string Metadata(string key) =>
            typeof(InternalMemberListTests).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .First(attribute => attribute.Key == key)
                .Value;

        /// <summary>
        /// True for members a consumer cannot name in code: private, internal, private protected,
        /// or no modifier at all. Protected and protected internal are subclass API, and public is
        /// public.
        /// </summary>
        private static bool IsHidden(SyntaxTokenList modifiers)
        {
            if (modifiers.Any(SyntaxKind.PublicKeyword)) return false;
            return !modifiers.Any(SyntaxKind.ProtectedKeyword) || modifiers.Any(SyntaxKind.PrivateKeyword);
        }

        /// <summary>
        /// Every name a reflection lookup could use to reach a hidden member of the package types:
        /// hidden fields, properties, methods and events, plus the backing field of every
        /// auto-property, which is private whatever the property's own accessibility.
        /// </summary>
        private static SortedSet<string> NamesInRuntimeSource()
        {
            var path = Path.GetFullPath(Metadata("RuntimeSourcePath"));
            Assert.That(File.Exists(path), Is.True, $"No runtime source at {path}");

            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetRoot();
            var names = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var type in root.DescendantNodes().OfType<ClassDeclarationSyntax>()
                         .Where(c => PackageTypes.Contains(c.Identifier.ValueText)))
            foreach (var member in type.Members)
            {
                if (member is PropertyDeclarationSyntax auto && auto.AccessorList != null &&
                    auto.AccessorList.Accessors.All(a => a.Body == null && a.ExpressionBody == null))
                    names.Add($"<{auto.Identifier.ValueText}>k__BackingField");

                if (!IsHidden(member.Modifiers)) continue;

                switch (member)
                {
                    case BaseFieldDeclarationSyntax field:   // fields and field-like events
                        foreach (var variable in field.Declaration.Variables) names.Add(variable.Identifier.ValueText);
                        break;
                    case PropertyDeclarationSyntax property: names.Add(property.Identifier.ValueText); break;
                    case MethodDeclarationSyntax method: names.Add(method.Identifier.ValueText); break;
                    case EventDeclarationSyntax @event: names.Add(@event.Identifier.ValueText); break;
                }
            }

            return names;
        }

        [Test]
        public void AnalyzerList_MatchesTheRuntimeSource()
        {
            var expected = NamesInRuntimeSource();
            var actual = new SortedSet<string>(SingletonInternals.MemberNames, StringComparer.Ordinal);

            Assert.That(expected, Does.Contain("s_instance"), "the source scan found nothing; check PackageTypes");
            Assert.That(actual.Except(expected), Is.Empty,
                "ERS0013 lists names the runtime no longer hides; remove them from SingletonInternals.MemberNames.");
            Assert.That(expected.Except(actual), Is.Empty,
                "The runtime hides members ERS0013 does not know; add them to SingletonInternals.MemberNames.");
        }
    }
}
