using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Khmer_Search
{
    partial class Khmer_Search
    {
        /// <summary>Required designer variable.</summary>
        private IContainer components = null;

        // ---- Controls (all editable in the Visual Studio designer) ----
        private Panel tabBarPanel;
        private FlowLayoutPanel tabStrip;
        private Button btnNewTab;

        private Panel navPanel;
        private Button btnBack;
        private Button btnForward;
        private Button btnReload;
        private Button btnHomeNav;
        private RoundedPanel addressHost;
        private TextBox txtAddress;
        private Button btnTheme;
        private Button btnFav;
        private Button btnMenu;

        private Panel loadingTrack;
        private Panel loadingBar;
        private FlowLayoutPanel favBar;

        private Panel viewHost;     // holds the home view + one WebView2 per open site
        private Panel logoPanel;
        private PictureBox picLogo;

        private Microsoft.Web.WebView2.WinForms.WebView2 browser;
        private ToolTip toolTip;
        private System.Windows.Forms.Timer loadTimer;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            components = new Container();
            ComponentResourceManager resources = new ComponentResourceManager(typeof(Khmer_Search));
            tabBarPanel = new Panel();
            tabStrip = new FlowLayoutPanel();
            btnNewTab = new Button();
            navPanel = new Panel();
            btnBack = new Button();
            btnForward = new Button();
            btnReload = new Button();
            btnHomeNav = new Button();
            addressHost = new RoundedPanel();

            txtAddress = new TextBox();
            btnTheme = new Button();
            btnFav = new Button();
            btnMenu = new Button();
            loadingTrack = new Panel();
            loadingBar = new Panel();
            favBar = new FlowLayoutPanel();
            viewHost = new Panel();
            browser = new Microsoft.Web.WebView2.WinForms.WebView2();
            logoPanel = new Panel();
            picLogo = new PictureBox();
            toolTip = new ToolTip(components);
            loadTimer = new System.Windows.Forms.Timer(components);
            tabBarPanel.SuspendLayout();
            tabStrip.SuspendLayout();
            navPanel.SuspendLayout();
            addressHost.SuspendLayout();
            loadingTrack.SuspendLayout();
            viewHost.SuspendLayout();
            ((ISupportInitialize)browser).BeginInit();
            logoPanel.SuspendLayout();
            ((ISupportInitialize)picLogo).BeginInit();
            SuspendLayout();
            // 
            // tabBarPanel
            // 
            tabBarPanel.BackColor = Color.FromArgb(232, 234, 237);
            tabBarPanel.Controls.Add(tabStrip);
            tabBarPanel.Dock = DockStyle.Top;
            tabBarPanel.Location = new Point(0, 0);
            tabBarPanel.Name = "tabBarPanel";
            tabBarPanel.Padding = new Padding(8, 6, 8, 0);
            tabBarPanel.Size = new Size(1200, 40);
            tabBarPanel.TabIndex = 4;
            // 
            // tabStrip
            // 
            tabStrip.BackColor = Color.FromArgb(232, 234, 237);
            tabStrip.Controls.Add(btnNewTab);
            tabStrip.Dock = DockStyle.Fill;
            tabStrip.Location = new Point(8, 6);
            tabStrip.Margin = new Padding(0);
            tabStrip.Name = "tabStrip";
            tabStrip.Size = new Size(1184, 34);
            tabStrip.TabIndex = 0;
            tabStrip.WrapContents = false;
            tabStrip.Resize += TabStrip_Resize;
            // 
            // btnNewTab
            // 
            btnNewTab.BackColor = Color.FromArgb(232, 234, 237);
            btnNewTab.Cursor = Cursors.Hand;
            btnNewTab.FlatAppearance.BorderSize = 0;
            btnNewTab.FlatAppearance.MouseOverBackColor = Color.FromArgb(216, 219, 224);
            btnNewTab.FlatStyle = FlatStyle.Flat;
            btnNewTab.Font = new Font("Segoe UI", 11.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            btnNewTab.ForeColor = Color.FromArgb(95, 99, 104);
            btnNewTab.Location = new Point(0, 0);
            btnNewTab.Margin = new Padding(0, 0, 4, 0);
            btnNewTab.Name = "btnNewTab";
            btnNewTab.Size = new Size(34, 34);
            btnNewTab.TabIndex = 0;
            btnNewTab.Text = "＋";
            toolTip.SetToolTip(btnNewTab, "Home page");
            btnNewTab.UseVisualStyleBackColor = false;
            btnNewTab.Click += BtnNewTab_Click;
            // 
            // navPanel
            // 
            navPanel.BackColor = Color.White;
            navPanel.Controls.Add(btnBack);
            navPanel.Controls.Add(btnForward);
            navPanel.Controls.Add(btnReload);
            navPanel.Controls.Add(btnHomeNav);
            navPanel.Controls.Add(addressHost);
            navPanel.Controls.Add(btnTheme);
            navPanel.Controls.Add(btnFav);
            navPanel.Controls.Add(btnMenu);
            navPanel.Dock = DockStyle.Top;
            navPanel.Location = new Point(0, 40);
            navPanel.Name = "navPanel";
            navPanel.Size = new Size(1200, 48);
            navPanel.TabIndex = 3;
            // 
            // btnBack
            // 
            btnBack.BackColor = Color.White;
            btnBack.Cursor = Cursors.Hand;
            btnBack.FlatAppearance.BorderSize = 0;
            btnBack.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 234, 237);
            btnBack.FlatStyle = FlatStyle.Flat;
            btnBack.Font = new Font("Segoe UI Symbol", 12F);
            btnBack.ForeColor = Color.FromArgb(95, 99, 104);
            btnBack.Location = new Point(8, 9);
            btnBack.Name = "btnBack";
            btnBack.Size = new Size(34, 30);
            btnBack.TabIndex = 0;
            btnBack.Text = "←";
            toolTip.SetToolTip(btnBack, "Back");
            btnBack.UseVisualStyleBackColor = false;
            btnBack.Click += BtnBack_Click;
            // 
            // btnForward
            // 
            btnForward.BackColor = Color.White;
            btnForward.Cursor = Cursors.Hand;
            btnForward.FlatAppearance.BorderSize = 0;
            btnForward.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 234, 237);
            btnForward.FlatStyle = FlatStyle.Flat;
            btnForward.Font = new Font("Segoe UI Symbol", 12F);
            btnForward.ForeColor = Color.FromArgb(95, 99, 104);
            btnForward.Location = new Point(46, 9);
            btnForward.Name = "btnForward";
            btnForward.Size = new Size(34, 30);
            btnForward.TabIndex = 1;
            btnForward.Text = "→";
            toolTip.SetToolTip(btnForward, "Forward");
            btnForward.UseVisualStyleBackColor = false;
            btnForward.Click += BtnForward_Click;
            // 
            // btnReload
            // 
            btnReload.BackColor = Color.White;
            btnReload.Cursor = Cursors.Hand;
            btnReload.FlatAppearance.BorderSize = 0;
            btnReload.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 234, 237);
            btnReload.FlatStyle = FlatStyle.Flat;
            btnReload.Font = new Font("Segoe UI Symbol", 12F);
            btnReload.ForeColor = Color.FromArgb(95, 99, 104);
            btnReload.Location = new Point(84, 9);
            btnReload.Name = "btnReload";
            btnReload.Size = new Size(34, 30);
            btnReload.TabIndex = 2;
            btnReload.Text = "⟳";
            toolTip.SetToolTip(btnReload, "Reload");
            btnReload.UseVisualStyleBackColor = false;
            btnReload.Click += BtnReload_Click;
            // 
            // btnHomeNav
            // 
            btnHomeNav.BackColor = Color.White;
            btnHomeNav.Cursor = Cursors.Hand;
            btnHomeNav.FlatAppearance.BorderSize = 0;
            btnHomeNav.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 234, 237);
            btnHomeNav.FlatStyle = FlatStyle.Flat;
            btnHomeNav.Font = new Font("Segoe UI Symbol", 13F);
            btnHomeNav.ForeColor = Color.FromArgb(95, 99, 104);
            btnHomeNav.Location = new Point(122, 9);
            btnHomeNav.Name = "btnHomeNav";
            btnHomeNav.Size = new Size(34, 30);
            btnHomeNav.TabIndex = 3;
            btnHomeNav.Text = "⌂";
            toolTip.SetToolTip(btnHomeNav, "Home page");
            btnHomeNav.UseVisualStyleBackColor = false;
            btnHomeNav.Click += BtnHome_Click;
            // 
            // addressHost
            // 
            addressHost.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            addressHost.BackColor = Color.White;
            addressHost.BorderColor = Color.Transparent;
            addressHost.Controls.Add(txtAddress);
            addressHost.CornerRadius = 16;
            addressHost.Cursor = Cursors.IBeam;
            addressHost.FillColor = Color.FromArgb(241, 243, 244);
            addressHost.Location = new Point(166, 8);
            addressHost.Name = "addressHost";
            addressHost.Size = new Size(884, 32);
            addressHost.TabIndex = 4;
            addressHost.Click += AddressHost_Click;
            // 
            // txtAddress
            // 
            txtAddress.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            txtAddress.BackColor = Color.FromArgb(241, 243, 244);
            txtAddress.BorderStyle = BorderStyle.None;
            txtAddress.Font = new Font("Segoe UI", 10.5F);
            txtAddress.Location = new Point(16, 6);
            txtAddress.Name = "txtAddress";
            txtAddress.PlaceholderText = "Search or enter website address";
            txtAddress.Size = new Size(852, 19);
            txtAddress.TabIndex = 0;
            txtAddress.Enter += TxtAddress_Enter;
            txtAddress.KeyDown += TxtAddress_KeyDown;
            txtAddress.Leave += TxtAddress_Leave;
            // 
            // btnTheme
            // 
            btnTheme.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnTheme.BackColor = Color.White;
            btnTheme.Cursor = Cursors.Hand;
            btnTheme.FlatAppearance.BorderSize = 0;
            btnTheme.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 234, 237);
            btnTheme.FlatStyle = FlatStyle.Flat;
            btnTheme.Font = new Font("Segoe UI Symbol", 13F);
            btnTheme.ForeColor = Color.FromArgb(95, 99, 104);
            btnTheme.Location = new Point(1056, 9);
            btnTheme.Name = "btnTheme";
            btnTheme.Size = new Size(36, 30);
            btnTheme.TabIndex = 7;
            btnTheme.Text = "☾";
            toolTip.SetToolTip(btnTheme, "Switch light / dark");
            btnTheme.UseVisualStyleBackColor = false;
            btnTheme.Click += BtnTheme_Click;
            // 
            // btnFav
            // 
            btnFav.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnFav.BackColor = Color.White;
            btnFav.Cursor = Cursors.Hand;
            btnFav.FlatAppearance.BorderSize = 0;
            btnFav.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 234, 237);
            btnFav.FlatStyle = FlatStyle.Flat;
            btnFav.Font = new Font("Segoe UI Symbol", 14F);
            btnFav.ForeColor = Color.FromArgb(95, 99, 104);
            btnFav.Location = new Point(1096, 9);
            btnFav.Name = "btnFav";
            btnFav.Size = new Size(36, 30);
            btnFav.TabIndex = 5;
            btnFav.Text = "☆";
            toolTip.SetToolTip(btnFav, "Add / remove favorite + site (Ctrl+D)");
            btnFav.UseVisualStyleBackColor = false;
            btnFav.Click += BtnFav_Click;
            // 
            // btnMenu
            // 
            btnMenu.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnMenu.BackColor = Color.White;
            btnMenu.Cursor = Cursors.Hand;
            btnMenu.FlatAppearance.BorderSize = 0;
            btnMenu.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 234, 237);
            btnMenu.FlatStyle = FlatStyle.Flat;
            btnMenu.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            btnMenu.ForeColor = Color.FromArgb(95, 99, 104);
            btnMenu.Location = new Point(1138, 9);
            btnMenu.Name = "btnMenu";
            btnMenu.Size = new Size(40, 30);
            btnMenu.TabIndex = 6;
            btnMenu.Text = "⋮";
            toolTip.SetToolTip(btnMenu, "Menu");
            btnMenu.UseVisualStyleBackColor = false;
            btnMenu.Click += BtnMenu_Click;
            // 
            // loadingTrack
            // 
            loadingTrack.BackColor = Color.FromArgb(232, 234, 237);
            loadingTrack.Controls.Add(loadingBar);
            loadingTrack.Dock = DockStyle.Top;
            loadingTrack.Location = new Point(0, 88);
            loadingTrack.Name = "loadingTrack";
            loadingTrack.Size = new Size(1200, 3);
            loadingTrack.TabIndex = 2;
            // 
            // loadingBar
            // 
            loadingBar.BackColor = Color.FromArgb(26, 115, 232);
            loadingBar.Location = new Point(0, 0);
            loadingBar.Name = "loadingBar";
            loadingBar.Size = new Size(0, 3);
            loadingBar.TabIndex = 0;
            loadingBar.Visible = false;
            // 
            // favBar
            // 
            favBar.BackColor = Color.White;
            favBar.Dock = DockStyle.Top;
            favBar.Location = new Point(0, 91);
            favBar.Name = "favBar";
            favBar.Padding = new Padding(8, 3, 8, 0);
            favBar.Size = new Size(1200, 32);
            favBar.TabIndex = 1;
            favBar.Visible = false;
            favBar.WrapContents = false;
            // 
            // viewHost
            // 
            viewHost.BackColor = Color.White;
            viewHost.Controls.Add(browser);
            viewHost.Dock = DockStyle.Fill;
            viewHost.Location = new Point(0, 233);
            viewHost.Name = "viewHost";
            viewHost.Size = new Size(1200, 487);
            viewHost.TabIndex = 0;
            // 
            // browser
            // 
            browser.AllowExternalDrop = true;
            browser.BackColor = Color.White;
            browser.CreationProperties = null;
            browser.DefaultBackgroundColor = Color.White;
            browser.Dock = DockStyle.Fill;
            browser.Location = new Point(0, 0);
            browser.Margin = new Padding(0);
            browser.Name = "browser";
            browser.Size = new Size(1200, 487);
            browser.TabIndex = 0;
            browser.ZoomFactor = 1D;
            // 
            // logoPanel
            // 
            logoPanel.BackColor = Color.White;
            logoPanel.Controls.Add(picLogo);
            logoPanel.Dock = DockStyle.Top;
            logoPanel.Location = new Point(0, 123);
            logoPanel.Name = "logoPanel";
            logoPanel.Size = new Size(1200, 110);
            logoPanel.TabIndex = 5;
            logoPanel.Visible = false;
            // 
            // picLogo
            // 
            picLogo.BackColor = Color.Transparent;
            picLogo.Cursor = Cursors.Hand;
            picLogo.Dock = DockStyle.Fill;
            picLogo.Location = new Point(0, 0);
            picLogo.Name = "picLogo";
            picLogo.Size = new Size(1200, 110);
            picLogo.SizeMode = PictureBoxSizeMode.Zoom;
            picLogo.TabIndex = 0;
            picLogo.TabStop = false;
            toolTip.SetToolTip(picLogo, "Double-click to change logo");
            picLogo.DoubleClick += PicLogo_DoubleClick;
            // 
            // loadTimer
            // 
            loadTimer.Interval = 30;
            loadTimer.Tick += LoadTimer_Tick;
            // 
            // Khmer_Search
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.White;
            ClientSize = new Size(1200, 720);
            Controls.Add(viewHost);
            Controls.Add(logoPanel);
            Controls.Add(favBar);
            Controls.Add(loadingTrack);
            Controls.Add(navPanel);
            Controls.Add(tabBarPanel);
            Icon = (Icon)resources.GetObject("$this.Icon");
            MinimumSize = new Size(800, 600);
            Name = "Khmer_Search";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Khmer Search";
            WindowState = FormWindowState.Maximized;
            Load += Khmer_Search_Load;
            tabBarPanel.ResumeLayout(false);
            tabStrip.ResumeLayout(false);
            navPanel.ResumeLayout(false);
            addressHost.ResumeLayout(false);
            addressHost.PerformLayout();
            loadingTrack.ResumeLayout(false);
            viewHost.ResumeLayout(false);
            ((ISupportInitialize)browser).EndInit();
            logoPanel.ResumeLayout(false);
            ((ISupportInitialize)picLogo).EndInit();
            ResumeLayout(false);
        }

        #endregion
    }
}