using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BlueprintManager.Icons
{
    /// <summary>One tab of the icon chooser.</summary>
    internal sealed class IconCategory
    {
        public IconCategory(string key, string tabIconId)
        {
            Key = key;
            TabIconId = tabIconId;
        }

        /// <summary>Stable id; also the translation key suffix <c>blueprint-manager.icon-category.&lt;Key&gt;</c>.</summary>
        public string Key { get; }

        /// <summary>Game icon id whose sprite is shown on the tab (null for "all": the caller picks one).</summary>
        public string TabIconId { get; }

        public bool IsAll => Key == IconCategories.AllKey;
    }

    /// <summary>
    /// Pure classification of game icon ids into tabs, by ordered rules on the id (the game exposes no category).
    /// Unknown ids (game update, other mods) fall into "misc", so nothing is ever hidden.
    /// </summary>
    internal static class IconCategories
    {
        public const string AllKey = "all";
        public const string MiscKey = "misc";
        public const string EmptyIconId = "Empty";

        public static readonly IReadOnlyList<IconCategory> Tabs = new[]
        {
            new IconCategory(AllKey, null),
            new IconCategory("symbols", "Number1"),
            new IconCategory("buildings", "Buildings"),
            new IconCategory("transport", "ShapeTransportGroup"),
            new IconCategory("signals", "SignalsCategory"),
            new IconCategory("platforms", "Platforms"),
            new IconCategory("trains", "Trains"),
            new IconCategory("rockets", "Rocket_tier4A"),
            new IconCategory("exotic", "ConverterShape_RGB"),
            new IconCategory(MiscKey, "Folder"),
        };

        private static readonly (Regex Pattern, string Key)[] Rules =
        {
            (Rx(@"^(Arrow|Number|Character)"), "symbols"),
            (Rx(@"^(Rocket_|ConverterCategory$|ConverterStation$)"), "rockets"),
            (Rx(@"^Converter"), "exotic"),
            (Rx(@"Train|Rail"), "trains"),
            (Rx(@"^layout\.|Platform|Island|Extraction"), "platforms"),
            (Rx(@"Fluid|Pipe|Pump"), "transport"),
            (Rx(@"Virtual|Wire|Logic|Signal|Button|Display|Label|Constant"), "signals"),
            (Rx(@"Belt|Splitter|Merger|Lift|FlowControl|ShapeTransport|ShapeExchange"), "transport"),
            (Rx(@"Cutter|Rotator|Stacker|Painter|Mixer|Swapper|PinPusher|Crystal|Extractor|Trash|Sandbox|^Buildings|^ShapeCategory"), "buildings"),
        };

        /// <summary>Category key of an icon id; null for the "Empty" icon, which every tab shows.</summary>
        public static string Classify(string iconId)
        {
            if (string.IsNullOrEmpty(iconId) || iconId == EmptyIconId)
            {
                return null;
            }

            foreach (var (pattern, key) in Rules)
            {
                if (pattern.IsMatch(iconId))
                {
                    return key;
                }
            }

            return MiscKey;
        }

        /// <summary>Whether a tile with this icon id is visible on the given tab.</summary>
        public static bool IsShown(string iconId, string tabKey)
        {
            if (tabKey == AllKey)
            {
                return true;
            }

            string key = Classify(iconId);
            return key == null || key == tabKey;
        }

        private static Regex Rx(string pattern) => new Regex(pattern, RegexOptions.CultureInvariant);
    }
}
