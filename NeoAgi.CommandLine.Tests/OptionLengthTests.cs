using Microsoft.Extensions.Configuration;
using NeoAgi.CommandLine.Exceptions;
using NUnit.Framework;
using System;
using System.IO;
using System.Linq;

namespace NeoAgi.CommandLine.Tests
{
    public class OptionLengthTests
    {
        private class Options
        {
            [Option(ShortName = "n", LongName = "name", MinLength = 2, MaxLength = 4)]
            public string Name { get; set; } = "default";

            [Option(LongName = "count", MaxLength = 2)]
            public int Count { get; set; }

            [Option(LongName = "note")]
            public string Note { get; set; } = "unused";

            [Option(LongName = "verbose")]
            public bool Verbose { get; set; }
        }

        [TestCase("ab")]
        [TestCase("abcd")]
        public void AcceptsInclusiveBounds(string name)
        {
            var args = new[] { "-n", name };
            Assert.That(args.GetOpts<Options>().Name, Is.EqualTo(name));
            Assert.That(args.FlattenOpts<Options>("App:")["App:Name"], Is.EqualTo(name));
        }

        [TestCase("--name=", OptionAttributeErrorReason.MIN_LENGTH)]
        [TestCase("-n=x", OptionAttributeErrorReason.MIN_LENGTH)]
        [TestCase("--name=abcde", OptionAttributeErrorReason.MAX_LENGTH)]
        public void ReportsLengthErrorsThroughBothPaths(string arg, OptionAttributeErrorReason reason)
        {
            var args = new[] { arg };
            var direct = Assert.Throws<CommandLineOptionParseException>(() => args.GetOpts<Options>());
            var builder = new ConfigurationBuilder().AddOpts<Options>(args);
            var config = Assert.Throws<CommandLineOptionParseException>(() => builder.Build());

            foreach (var error in new[] { direct!, config! })
            {
                var failure = error.OptionsWithErrors.Single();
                Assert.That(failure.Option.LongName, Is.EqualTo("name"));
                Assert.That(failure.Reason, Is.EqualTo(reason));
            }
        }

        [Test]
        public void LeavesOmittedOptionsAndUnconstrainedValuesAlone()
        {
            var args = new[] { "--verbose", "--note=" };
            var result = args.GetOpts<Options>();
            Assert.That(result.Name, Is.EqualTo("default"));
            Assert.That(result.Note, Is.Empty);
            Assert.That(result.Verbose, Is.True);
            Assert.That(args.FlattenOpts<Options>(), Does.Not.ContainKey("Name"));
        }

        [Test]
        public void ChecksLengthBeforeTypeConversion()
        {
            var args = new[] { "--count=12345678901234567890" };
            var error = Assert.Throws<CommandLineOptionParseException>(() => args.GetOpts<Options>());
            Assert.That(error!.OptionsWithErrors.Single().Reason, Is.EqualTo(OptionAttributeErrorReason.MAX_LENGTH));
        }

        [Test]
        public void ChecksBothAliasesInShortThenLongOrder()
        {
            var args = new[] { "--name=long", "-n", "ab" };
            Assert.That(args.GetOpts<Options>().Name, Is.EqualTo("long"));
            Assert.That(args.FlattenOpts<Options>()["Name"], Is.EqualTo("long"));

            var invalid = new[] { "-n=", "--name=good" };
            Assert.Throws<CommandLineOptionParseException>(() => invalid.GetOpts<Options>());
            Assert.Throws<CommandLineOptionParseException>(() => invalid.FlattenOpts<Options>());
        }

        [Test]
        public void ValuelessFlagsStillUseTheParsedValue()
        {
            var args = new[] { "--name" };
            Assert.That(args.GetOpts<Options>().Name, Is.EqualTo("true"));
            Assert.That(args.FlattenOpts<Options>()["Name"], Is.EqualTo("true"));
        }

        private class InvalidOptions
        {
            [Option(LongName = "name", MinLength = 4, MaxLength = 2)]
            public string Name { get; set; } = string.Empty;
        }

        [Test]
        public void RejectsInconsistentBounds()
        {
            Assert.Throws<InvalidOperationException>(() => Array.Empty<string>().GetOpts<InvalidOptions>());
        }

        [Test]
        public void ShowsConfiguredBoundsInHelp()
        {
            using var output = new StringWriter();
            OptionManager.PrintHelpOptions<Options>(output);
            Assert.That(output.ToString(), Does.Contain("min length 2").And.Contain("max length 4"));
        }

        private class RequiredOptions
        {
            [Option(LongName = "file", Required = true)]
            public string File { get; set; } = string.Empty;

            [Option(ShortName = "t", LongName = "token", Required = true, MinLength = 1)]
            public string Token { get; set; } = string.Empty;
        }

        [Test]
        public void CombinesEmptyAndMissingValueErrorsInHelp()
        {
            using var output = new StringWriter();
            var args = new[] { "-t", "" };
            var error = Assert.Throws<CommandLineOptionParseException>(() => args.GetOpts<RequiredOptions>(output));
            Assert.That(error!.OptionsWithErrors.Select(e => e.Reason),
                Is.EquivalentTo(new[] { OptionAttributeErrorReason.REQUIRED, OptionAttributeErrorReason.MIN_LENGTH }));
            Assert.That(output.ToString(), Does.Contain("-t or --token").And.Contain("at least 1"));
        }

        [Test]
        public void ConfigurationErrorsDoNotEchoTheValue()
        {
            using var output = new StringWriter();
            var args = new[] { "--name", "private-value" };
            Assert.Throws<CommandLineOptionParseException>(() => args.FlattenOpts<Options>(output: output));
            Assert.That(output.ToString(), Does.Contain("at most 4").And.Not.Contain("private-value"));
        }
    }
}
