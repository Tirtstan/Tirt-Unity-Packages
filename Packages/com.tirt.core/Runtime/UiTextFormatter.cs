using System;
using Unity.Scripting.LifecycleManagement;
using Unity.SmartStrings;
using Unity.SmartStrings.Core.Formatting;
using Unity.SmartStrings.Core.Parsing;
using Unity.SmartStrings.Extensions;
using Unity.SmartStrings.Utilities;
using UnityEngine;

namespace Tirt.Core
{
    /// <summary>
    /// Formats Inspector-authored UI text patterns with Unity Smart Strings. Standard <see cref="string.Format"/>
    /// patterns work identically, plus English plural forms such as <c>{0:plural:{} bot|{} bots}</c>.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class UiTextFormatter
    {
        private static readonly IFormatProvider EnglishPlurals = new CustomPluralRuleProvider(
            PluralRules.GetPluralRule("en")
        );

        /// <summary>
        /// Formats <paramref name="value"/> using <paramref name="format"/>. Logs an error naming the invalid pattern
        /// and <paramref name="context"/> and returns an empty string on syntax failure.
        /// </summary>
        public static string Format(string format, object value, UnityEngine.Object context = null)
        {
            try
            {
                return Smart.Format(EnglishPlurals, format, value);
            }
            catch (Exception exception) when (exception is FormattingException or ParsingErrors)
            {
                Debug.LogError(
                    $"{(context != null ? context.name : "UI text")} has an invalid text format '{format}' for value '{value}': {exception.Message}",
                    context
                );
                return string.Empty;
            }
        }
    }
}
