using System.Collections.Generic;

namespace MalbersAnimations.Controls
{
    /// <summary>
    /// Lets a product claim a character action for its own section: QuestForge's journal and map buttons live in the
    /// character's input, but players look for them under QuestForge. A claim can also say when the action acts (its
    /// contexts), for example Advance dialogue only in dialogue, so it may share A with Jump.
    /// </summary>
    public static class ControlSections
    {
        private static readonly Dictionary<string, (string section, ControlContext contexts)> claims =
            new Dictionary<string, (string, ControlContext)>();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => claims.Clear();

        /// <summary>Lists <paramref name="action"/> under <paramref name="section"/>; ControlContext.None keeps its contexts.</summary>
        public static void Claim(string action, string section, ControlContext contexts = ControlContext.None)
        {
            if (string.IsNullOrEmpty(action) || string.IsNullOrEmpty(section)) return;
            claims[action] = (section, contexts);
        }

        public static void Release(string action) => claims.Remove(action);

        /// <summary>Applies any claim to a row a character provider built.</summary>
        public static void Apply(ControlBindingRow row)
        {
            if (row == null || !claims.TryGetValue(row.Action, out (string section, ControlContext contexts) claim)) return;
            row.Section = claim.section;
            if (claim.contexts != ControlContext.None) row.Contexts = claim.contexts;
        }
    }
}
