using System.Drawing;
using System.Windows.Forms;

namespace CustomRPC
{
    /// <summary>
    /// Color scheme based on current mode.
    /// </summary>
    public static class CurrentColors
    {
        public static Color AccentOrange => Properties.Settings.Default.darkMode
            ? Color.FromArgb(255, 133, 51)
            : Color.FromArgb(221, 92, 18);
        public static Color AccentOrangeHover => Properties.Settings.Default.darkMode
            ? Color.FromArgb(255, 153, 79)
            : Color.FromArgb(230, 109, 45);
        public static Color AccentPurple => Properties.Settings.Default.darkMode
            ? Color.FromArgb(118, 77, 201)
            : Color.FromArgb(111, 67, 196);
        public static Color AccentPurpleHover => Properties.Settings.Default.darkMode
            ? Color.FromArgb(129, 91, 207)
            : Color.FromArgb(91, 49, 170);
        public static Color ButtonText => Color.White;
        public static Color BgMenu => Properties.Settings.Default.darkMode
            ? Color.FromArgb(30, 31, 36)
            : Color.FromArgb(246, 247, 249);
        public static Color BgInactive => Color.FromArgb(47, 49, 54);
        public static Color BgHover => Color.FromArgb(52, 55, 60);
        public static Color BgActive => Color.FromArgb(57, 60, 67);
        public static Color CheckBg => Color.FromArgb(61, 73, 162);
        public static Color CheckHover => Color.FromArgb(72, 86, 193);
        public static Color TextInactive => Color.FromArgb(142, 146, 151);
        public static Color BgColor { get; private set; }
        public static Color BgTextFields { get; private set; }
        public static Color BgTextFieldsSuccess { get; private set; }
        public static Color BgTextFieldsError { get; private set; }
        public static Color TextColor { get; private set; }

        static CurrentColors()
        {
            Update();
        }

        /// <summary>
        /// Updates colors according to currently set dark mode setting.
        /// </summary>
        public static void Update()
        {
            if (Properties.Settings.Default.darkMode)
            {
                BgColor = Color.FromArgb(55, 57, 63);
                BgTextFields = Color.FromArgb(65, 68, 75);
                BgTextFieldsSuccess = Color.FromArgb(50, 150, 50);
                BgTextFieldsError = Color.FromArgb(150, 50, 50);
                TextColor = Color.White;
            }
            else
            {
                BgColor = Color.FromArgb(255, 255, 255);
                BgTextFields = Color.FromArgb(235, 237, 239);
                BgTextFieldsSuccess = Color.FromArgb(192, 255, 192);
                BgTextFieldsError = Color.FromArgb(255, 192, 192);
                TextColor = Color.FromName("ControlText");
            }
        }
    }

    internal class DarkModeColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => CurrentColors.BgMenu;
        public override Color MenuBorder => CurrentColors.BgActive;
        public override Color SeparatorDark => CurrentColors.BgActive;
        public override Color SeparatorLight => CurrentColors.BgActive;
        public override Color MenuItemSelected => CurrentColors.BgHover;
        public override Color MenuItemPressedGradientBegin => CurrentColors.BgActive;
        public override Color MenuItemPressedGradientEnd => MenuItemPressedGradientBegin;
        public override Color MenuItemPressedGradientMiddle => MenuItemPressedGradientBegin;
        public override Color MenuItemSelectedGradientBegin => CurrentColors.BgHover;
        public override Color MenuItemSelectedGradientEnd => MenuItemSelectedGradientBegin;
        public override Color ImageMarginGradientBegin => CurrentColors.BgInactive;
        public override Color ImageMarginGradientMiddle => ImageMarginGradientBegin;
        public override Color ImageMarginGradientEnd => ImageMarginGradientBegin;
        public override Color CheckSelectedBackground => CurrentColors.CheckBg;
        public override Color CheckBackground => CurrentColors.CheckHover;
        public override Color MenuItemBorder => CurrentColors.BgActive;
    }

    internal class DarkModeRenderer : ToolStripProfessionalRenderer
    {
        public DarkModeRenderer() : base(new DarkModeColorTable()) { }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            base.OnRenderToolStripBorder(e);

            e.Graphics.DrawRectangle(new Pen(CurrentColors.BgActive, 2), e.AffectedBounds);
            e.Graphics.FillRectangle(new SolidBrush(CurrentColors.BgInactive), e.ConnectedArea);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.ForeColor == Control.DefaultForeColor ? CurrentColors.TextColor : e.Item.ForeColor;

            base.OnRenderItemText(e);
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.ToolStrip.BackColor = e.ToolStrip is ToolStripDropDown
                ? CurrentColors.BgMenu
                : CurrentColors.BgInactive;

            base.OnRenderToolStripBackground(e);
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            base.OnRenderItemImage(e);

            if (e.Item.Tag == null)
                return;

            if (e.Item.Image.Tag == null || (string)e.Item.Image.Tag == "light")
            {
                e.Item.Image = Properties.Resources.globe_white;
                e.Item.Image.Tag = "dark";
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = CurrentColors.TextColor;

            base.OnRenderArrow(e);
        }
    }

    internal class LightModeRenderer : ToolStripProfessionalRenderer
    {
        public LightModeRenderer() : base(new LightModeColorTable()) { }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.ToolStrip.BackColor = Color.FromArgb(242, 243, 245);

            base.OnRenderToolStripBackground(e);
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            base.OnRenderItemImage(e);

            if (e.Item.Tag == null)
                return;

            if (e.Item.Image.Tag == null || (string)e.Item.Image.Tag == "dark")
            {
                e.Item.Image = Properties.Resources.globe;
                e.Item.Image.Tag = "light";
            }
        }
    }

    internal class LightModeColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => CurrentColors.BgMenu;
        public override Color MenuBorder => Color.FromArgb(218, 221, 226);
        public override Color MenuItemSelected => Color.FromArgb(232, 235, 242);
        public override Color MenuItemSelectedGradientBegin => MenuItemSelected;
        public override Color MenuItemSelectedGradientEnd => MenuItemSelected;
        public override Color MenuItemPressedGradientBegin => Color.FromArgb(222, 225, 233);
        public override Color MenuItemPressedGradientMiddle => MenuItemPressedGradientBegin;
        public override Color MenuItemPressedGradientEnd => MenuItemPressedGradientBegin;
    }
}
