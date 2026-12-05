using System;
using System.Collections.Generic;
using MalbersAnimations.ControlPrompts;
using TMPro;
using UnityEngine;

namespace MalbersAnimations.Controls.UI
{
    /// <summary>
    /// How the shared Controls screen looks. The product that shows it fills this in (Inventory V3 from its theme,
    /// QuestForge from its palette and font); <see cref="Default"/> is the palette both products already share.
    /// </summary>
    [Serializable]
    public sealed class ControlsStyle
    {
        public Color Window = Hex(0x0B0C0F, 0.97f);
        public Color Surface = Hex(0x17191F);
        public Color Raised = Hex(0x262A36);
        public Color Rule = new Color(0.925f, 0.902f, 0.839f, 0.12f);
        public Color Dim = new Color(0f, 0f, 0f, 0.5f);
        public Color Text = Hex(0xECE6D6);
        public Color Muted = Hex(0x8E8B82);
        public Color Accent = Hex(0xFFD940);
        public Color OnAccent = Hex(0x0B0C0F);
        public Color Gain = Hex(0x70C266);
        public Color Loss = Hex(0xDB6654);
        public Color Info = Hex(0x6FB3C9);
        public Color Destructive = Hex(0xDB6654);
        public TMP_FontAsset Font;
        public float TitleSize = 36f;
        public float RowSize = 20f;
        public float CaptionSize = 16f;
        public float EyebrowSize = 12f;
        public bool Italic = true;
        /// <summary>A rounded panel sprite (optional).</summary>
        public Sprite Panel;
        /// <summary>A pill sprite for key chips (optional).</summary>
        public Sprite Pill;
        public List<ControlPromptSet> PromptSets = new List<ControlPromptSet>();

        public static ControlsStyle Default => new ControlsStyle();

        public ControlsStyle Copy()
        {
            var copy = (ControlsStyle)MemberwiseClone();
            copy.PromptSets = new List<ControlPromptSet>(PromptSets ?? new List<ControlPromptSet>());
            return copy;
        }

        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
    }

    /// <summary>Where the screen's words come from; a product plugs in its localization. Keys are "controls.*".</summary>
    public interface IControlsText
    {
        string Get(string key, string fallback);
    }

    /// <summary>English: the fallback text.</summary>
    public sealed class DefaultControlsText : IControlsText
    {
        public static readonly DefaultControlsText Instance = new DefaultControlsText();
        public string Get(string key, string fallback) => fallback;
    }

    /// <summary>The screen's own commands. Hosts forward their input as these, so they follow the host's rebinds.</summary>
    public enum ControlsCommand
    {
        Back,
        PreviousTab,
        NextTab,
        Reset,
        ResetAll,
        Confirm
    }

    /// <summary>How the screen was opened: which product's section to start at, and which device tab.</summary>
    public struct ControlsOpenRequest
    {
        /// <summary>The provider id whose section the screen starts at, such as "questforge"; null starts at the top.</summary>
        public string ProviderId;
        public ControlDevice? Device;

        public static ControlsOpenRequest For(string providerId, ControlDevice? device = null) =>
            new ControlsOpenRequest { ProviderId = providerId, Device = device };
    }

    /// <summary>
    /// A product that can show the shared Controls screen. With several installed, <see cref="ControlsScreenHosts.Open"/>
    /// uses the preferred one, so every entry point opens the same screen in the same place.
    /// </summary>
    public interface IControlsScreenHost
    {
        /// <summary>Higher wins when several products can show the screen.</summary>
        int Priority { get; }
        bool CanShowControls { get; }
        bool ControlsOpen { get; }
        bool OpenControls(ControlsOpenRequest request);
        void CloseControls();
    }

    /// <summary>Every product that can show the shared Controls screen.</summary>
    public static class ControlsScreenHosts
    {
        private static readonly List<IControlsScreenHost> hosts = new List<IControlsScreenHost>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => hosts.Clear();

        public static void Register(IControlsScreenHost host)
        {
            if (host != null && !hosts.Contains(host)) hosts.Add(host);
        }

        public static void Unregister(IControlsScreenHost host) => hosts.Remove(host);

        /// <summary>The host that shows the screen: the highest priority that can.</summary>
        public static IControlsScreenHost Preferred
        {
            get
            {
                IControlsScreenHost best = null;
                foreach (IControlsScreenHost host in hosts)
                {
                    if (host == null || (host is UnityEngine.Object unityObject && unityObject == null) || !host.CanShowControls) continue;
                    if (best == null || host.Priority > best.Priority) best = host;
                }
                return best;
            }
        }

        /// <summary>True while any host shows the screen.</summary>
        public static bool AnyOpen
        {
            get
            {
                foreach (IControlsScreenHost host in hosts)
                    if (host != null && !(host is UnityEngine.Object unityObject && unityObject == null) && host.ControlsOpen) return true;
                return false;
            }
        }

        /// <summary>Opens the one Controls screen through the preferred host. Only one is ever open.</summary>
        public static bool Open(ControlsOpenRequest request)
        {
            if (AnyOpen) return true;
            IControlsScreenHost host = Preferred;
            return host != null && host.OpenControls(request);
        }
    }
}
