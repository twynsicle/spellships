using Spellships.Configs;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// The per-entity stack of things that float above a combatant: a nameplate and a health bar.
    /// One widget is pooled per combatant by <see cref="WorldHealthBarsController"/>, which positions
    /// it at the entity's screen-projected anchor; the widget owns the relative layout so the two
    /// never overlap and each shows/hides independently (a full-health enemy still shows its name).
    ///
    /// The widget box is a zero-size point at the anchor; both children are absolutely positioned
    /// from it by fixed offsets — the bar's bottom at the anchor, the name a constant gap above the
    /// bar's top — so toggling one never reflows the other. <see cref="ApplyLayout"/> re-reads the
    /// config each frame (cheaply, only writing on change) so size/font/gap edits update live.
    /// </summary>
    public sealed class OverheadWidget : VisualElement
    {
        private readonly Label nameLabel;
        private readonly HealthBarElement healthBar;
        private string lastName;

        // Last layout values applied, so ApplyLayout only touches styles when the config changes.
        private float lastBarWidth = float.NaN;
        private float lastBarHeight = float.NaN;
        private float lastNameFontSize = float.NaN;
        private float lastNameGap = float.NaN;

        public OverheadWidget()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("overhead");
            style.position = Position.Absolute;
            style.width = 0f;
            style.height = 0f;

            healthBar = new HealthBarElement();
            healthBar.style.position = Position.Absolute;
            healthBar.style.left = Length.Percent(50f);
            healthBar.style.bottom = 0f;
            healthBar.style.translate = new Translate(Length.Percent(-50f), 0f);
            healthBar.style.display = DisplayStyle.None;
            Add(healthBar);

            nameLabel = new Label { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("overhead__name");
            nameLabel.style.position = Position.Absolute;
            nameLabel.style.left = Length.Percent(50f);
            nameLabel.style.translate = new Translate(Length.Percent(-50f), 0f);
            nameLabel.style.display = DisplayStyle.None;
            Add(nameLabel);
        }

        /// <summary>
        /// Applies size/font/gap from config; only writes styles when a value actually changed, so it
        /// is cheap to call every frame and lets these settings tune live in the editor.
        /// </summary>
        public void ApplyLayout(OverheadWidgetConfig config)
        {
            if (config.barWidth == lastBarWidth && config.barHeight == lastBarHeight
                && config.nameFontSize == lastNameFontSize && config.nameGap == lastNameGap)
            {
                healthBar.Configure(config.numberFontSize);
                return;
            }

            lastBarWidth = config.barWidth;
            lastBarHeight = config.barHeight;
            lastNameFontSize = config.nameFontSize;
            lastNameGap = config.nameGap;

            healthBar.style.width = config.barWidth;
            healthBar.style.height = config.barHeight;
            healthBar.Configure(config.numberFontSize);

            nameLabel.style.fontSize = config.nameFontSize;
            // Sit the name a constant gap above the bar's top; fixed offset (not a flex stack) so it
            // doesn't move when the bar shows/hides.
            nameLabel.style.bottom = config.barHeight + config.nameGap;
        }

        /// <summary>Shows the nameplate with the given text/colour; rebuilds the string only on change.</summary>
        public void SetName(string text, Color color)
        {
            if (nameLabel.style.display.value != DisplayStyle.Flex)
            {
                nameLabel.style.display = DisplayStyle.Flex;
            }

            if (text != lastName)
            {
                nameLabel.text = text;
                lastName = text;
            }

            nameLabel.style.color = color;
        }

        /// <summary>Hides the nameplate.</summary>
        public void HideName()
        {
            if (nameLabel.style.display.value != DisplayStyle.None)
            {
                nameLabel.style.display = DisplayStyle.None;
                lastName = null;
            }
        }

        /// <summary>Shows the health bar and advances its fill/ghost for this frame.</summary>
        public void ShowHealth(Color fill, Color empty, Color ghost, Color tick, Color border,
            int segments, float fraction, float dt, float holdSeconds, float easeSpeed)
        {
            if (healthBar.style.display.value != DisplayStyle.Flex)
            {
                healthBar.style.display = DisplayStyle.Flex;
            }

            healthBar.SetColors(fill, empty, ghost, tick, border);
            healthBar.SetSegments(segments);
            healthBar.SetHealth(fraction, dt, holdSeconds, easeSpeed);
        }

        /// <summary>Hides the health bar (and its number).</summary>
        public void HideHealth()
        {
            if (healthBar.style.display.value != DisplayStyle.None)
            {
                healthBar.style.display = DisplayStyle.None;
            }

            healthBar.HideNumber();
        }

        /// <summary>Shows a numeric HP readout over the bar (e.g. on outposts).</summary>
        public void SetNumber(int value)
        {
            healthBar.SetNumberText(value.ToString());
        }

        /// <summary>Hides the numeric readout.</summary>
        public void HideNumber()
        {
            healthBar.HideNumber();
        }
    }
}
