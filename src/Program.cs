using System.Data;
using System.Globalization;
using System.Drawing.Printing;

static class Program
{
    public const string Version = "إصدار 2026م";
    [STAThread]
    static void Main()
    {
        var culture = new CultureInfo("ar-EG");
        culture.NumberFormat.DigitSubstitution = DigitShapes.None;
        culture.NumberFormat.NativeDigits = new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        culture.DateTimeFormat.Calendar = new GregorianCalendar();
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (s, e) =>
            MessageBox.Show(Ui.Err(e.Exception), "منظومة التاجر", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Db.Init();
        Responsive.Start();
        Keyboard.Start();
        Application.Run(new LoginForm());
    }
}

static class Ui
{
    public static Form Form(string title, int w = 1100, int h = 720)
    {
        var f = new Form
        {
            Text = title, Width = w, Height = h, RightToLeft = RightToLeft.Yes,
            RightToLeftLayout = false, StartPosition = FormStartPosition.CenterScreen,
            Font = new Font("Segoe UI", 11, FontStyle.Bold), BackColor = Color.FromArgb(233, 233, 233)
        };
        return f;
    }
    public static Label L(string t, int x, int y) => new() { Text = t, Location = new Point(x, y), AutoSize = true };
    public static TextBox T(int x, int y, int w = 200) => new() { Location = new Point(x, y), Width = w };
    public static Button B(string t, int x, int y, int w = 150, int h = 42)
    {
        var b = new Button { Text = t, Location = new Point(x, y), Width = w, Height = h };
        return b;
    }
    public static DataGridView Grid(int x, int y, int w, int h)
    {
        var g = new DataGridView
        {
            Location = new Point(x, y), Width = w, Height = h, ReadOnly = true,
            AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RightToLeft = RightToLeft.Yes, SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(47, 93, 168);
        g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        g.EnableHeadersVisualStyles = false;
        g.DataError += (s, e) => { e.ThrowException = false; e.Cancel = true; };
        g.DataBindingComplete += (s, e) =>
        {
            foreach (DataGridViewColumn c in g.Columns)
                if (c is DataGridViewImageColumn)
                {
                    var t = new DataGridViewTextBoxColumn
                    {
                        DataPropertyName = c.DataPropertyName, HeaderText = c.HeaderText,
                        Name = c.Name, Width = c.Width
                    };
                    int i = c.Index; g.Columns.RemoveAt(i); g.Columns.Insert(i, t);
                }
        };
        return g;
    }
    public static string Err(Exception ex) =>
        ex.Message.Any(c => c >= '\u0600' && c <= '\u06FF') ? ex.Message
        : ex.Message.Contains("UNIQUE") ? "هذه البيانات موجودة مسبقاً، تحقق من التكرار"
        : "حدث خطأ غير متوقع، لم تُحفظ بيانات ناقصة. أعد المحاولة";
    public static double Num(TextBox t) => double.TryParse(t.Text, out var v) ? v : 0;
    public static decimal NumD(TextBox t) => decimal.TryParse(t.Text,
        System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0m;
    public static void PrintText(string title, string body, bool thermal)
    {
        var doc = new PrintDocument();
        if (thermal)
            doc.DefaultPageSettings.PaperSize = new PaperSize("Thermal 80mm", 315, 1100);
        else
            doc.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
        string printer = Db.GetSetting(thermal ? "thermal_printer" : "a4_printer");
        if (!string.IsNullOrWhiteSpace(printer)) doc.PrinterSettings.PrinterName = printer.Trim();
        var lines = body.Split('\n'); int idx = 0; bool first = true;
        doc.PrintPage += (s, e) =>
        {
            using var f1 = new Font("Segoe UI", thermal ? 11 : 16, FontStyle.Bold);
            using var f2 = new Font("Segoe UI", thermal ? 10 : 12);
            float y = e.MarginBounds.Top;
            if (first) { e.Graphics.DrawString(title, f1, Brushes.Black, e.MarginBounds.Left, y); y += 40; first = false; }
            float lh = thermal ? 22 : 28;
            while (idx < lines.Length && y + lh <= e.MarginBounds.Bottom)
            {
                e.Graphics.DrawString(lines[idx++], f2, Brushes.Black, e.MarginBounds.Left, y);
                y += lh;
            }
            e.HasMorePages = idx < lines.Length; // لا يضيع أي سطر خارج الصفحة
        };
        using var dlg = new PrintDialog { Document = doc };
        if (dlg.ShowDialog() == DialogResult.OK) doc.Print();
    }
}

class LoginForm : Form
{
    public LoginForm()
    {
        Text = "منظومة التاجر للمبيعات والمخزون والحسابات – " + Program.Version;
        WindowState = FormWindowState.Maximized; MinimumSize = new Size(720, 520);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(0, 90, 180);
        Font = new Font("Segoe UI", 13, FontStyle.Bold);

        var user = new TextBox
        {
            Dock = DockStyle.Fill, Text = "مدير", TextAlign = HorizontalAlignment.Center,
            Font = new Font("Segoe UI", 15, FontStyle.Bold),
            AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.CustomSource
        };
        foreach (System.Data.DataRow r in Db.Table("SELECT name FROM users WHERE active=1 ORDER BY id").Rows)
            user.AutoCompleteCustomSource.Add(r["name"].ToString());
        var pass = new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 15, FontStyle.Bold), TextAlign = HorizontalAlignment.Center };
        var ok = new Button { Text = "✔ موافق", Dock = DockStyle.Fill, Height = 56, BackColor = Color.FromArgb(31, 168, 74), ForeColor = Color.White, Font = new Font("Segoe UI", 15, FontStyle.Bold) };
        var cancel = new Button { Text = "✖ تراجع", Dock = DockStyle.Fill, Height = 56, BackColor = Color.FromArgb(224, 32, 32), ForeColor = Color.White, Font = new Font("Segoe UI", 15, FontStyle.Bold) };
        ok.Click += (s, e) =>
        {
            var login = Db.Login(user.Text.Trim(), pass.Text);
            if (login is { active: true })
            {
                Db.CurrentUser = user.Text.Trim();
                Db.CurrentPerms = login.Value.perms;
                Db.Audit("تسجيل دخول", "");
                Hide(); new MainForm().ShowDialog(); Close();
            }
            else if (login != null) MessageBox.Show("هذا الحساب معطّل", "التاجر", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else MessageBox.Show("بيانات دخول غير صحيحة", "التاجر", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        cancel.Click += (s, e) => pass.Clear();

        Label Lbl(string t) => new() { Text = t, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(8, 43, 107) };
        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, BackColor = Color.White,
            Padding = new Padding(28), RightToLeft = RightToLeft.No
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 215));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        var title = new Label
        {
            Text = "التاجر | AL TAJER\nمنظومة التاجر للمبيعات والمخزون والحسابات",
            Font = new Font("Segoe UI", 17, FontStyle.Bold), Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(8, 43, 107)
        };
        card.Controls.Add(title, 0, 0); card.SetColumnSpan(title, 2);
        card.Controls.Add(user, 0, 1); card.Controls.Add(Lbl("اسم المستخدم"), 1, 1);
        var passPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, RightToLeft = RightToLeft.No
        };
        passPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
        passPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pass.BorderStyle = BorderStyle.None;
        var eye = new Button
        {
            Text = "👁", Dock = DockStyle.Fill, TabStop = false,
            Font = new Font("Segoe UI", 14), BackColor = Color.White, FlatStyle = FlatStyle.Flat
        };
        eye.FlatAppearance.BorderSize = 0;
        eye.Click += (s, e) => { pass.UseSystemPasswordChar = !pass.UseSystemPasswordChar; pass.Focus(); };
        pass.UseSystemPasswordChar = true;
        passPanel.Controls.Add(eye, 0, 0); passPanel.Controls.Add(pass, 1, 0);
        card.Controls.Add(passPanel, 0, 2); card.Controls.Add(Lbl("كلمة المرور"), 1, 2);
        card.Controls.Add(ok, 0, 3); card.Controls.Add(cancel, 1, 3);
        var ver = new Label { Text = Program.Version, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(8, 43, 107) };
        card.Controls.Add(ver, 0, 4); card.SetColumnSpan(ver, 2);
        foreach (Control c in card.Controls) c.Margin = new Padding(6);

        // البطاقة في منتصف الشاشة الزرقاء من كل الاتجاهات
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3, RightToLeft = RightToLeft.No };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 840));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 500));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        root.Controls.Add(card, 1, 1);
        Controls.Add(root);
        // Enter: من اسم المستخدم إلى كلمة المرور، ومن كلمة المرور تنفيذ الدخول
        user.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; pass.Focus(); pass.SelectAll(); }
        };
        pass.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; ok.PerformClick(); }
        };
        Shown += (s, e) => { user.Focus(); user.SelectAll(); };
    }
}

class MainForm : Form
{
    Label cash;
    public MainForm()
    {
        Text = "منظومة التاجر للمبيعات والمخزون والحسابات – " + Program.Version;
        Width = 1250; Height = 800; WindowState = FormWindowState.Maximized; MinimumSize = new Size(900, 600); RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 11, FontStyle.Bold);
        var menu = new MenuStrip { RightToLeft = RightToLeft.Yes };
        var menuActions = new Dictionary<string, Action>
        {
            ["حركة الفواتير"] = () => Guard("reports", () => new ReportForm().ShowDialog()),
            ["عملاء"] = () => Guard("customers", () => new CustomerForm().ShowDialog()),
            ["المصروفات"] = () => Guard("expenses", () => new ExpenseForm().ShowDialog()),
            ["الأصول"] = () => new SimpleForm("assets", "الأصول").ShowDialog(),
            ["الموظفين"] = () => new SimpleForm("employees", "بطاقة موظف").ShowDialog(),
            ["المعاملات المالية"] = () => new SimpleForm("bank_movements", "حركة المصارف").ShowDialog(),
            ["التقارير"] = () => Guard("reports", () => new ReportForm().ShowDialog()),
            ["القوائم"] = () => Guard("items", () => new ItemForm().ShowDialog()),
            ["المخزن"] = () => Guard("items", () => new WarehouseForm().ShowDialog()),
            ["الصلاحيات"] = () => Guard("users", () => new UsersForm().ShowDialog()),
            ["سندات قبض وصرف"] = () => Guard("vouchers", () => new VoucherForm().ShowDialog()),
            ["الإعدادات"] = () => Guard("settings", () => new SettingsForm().ShowDialog()),
            ["المحاسبة"] = () => Guard("profit", () => new ReportForm().ShowDialog()),
            ["بنود العمل"] = () => Guard("items", () => new ItemForm().ShowDialog()),
            ["حول"] = () => new AboutForm().ShowDialog(),
            ["إرجاع شراء"] = () => Guard("purchase", () => new InvoiceForm("إرجاع شراء").ShowDialog()),
            ["خدمات الصيانة"] = () => Guard("settings", () => new MaintenanceForm().ShowDialog()),
        };
        foreach (var kv in menuActions)
        {
            var item = new ToolStripMenuItem(kv.Key);
            var act = kv.Value;
            item.Click += (s, e) => { act(); RefreshCash(); };
            menu.Items.Add(item);
        }
        var exit = new ToolStripMenuItem("خروج"); exit.Click += (s, e) => Close(); menu.Items.Add(exit);
        MainMenuStrip = menu; Controls.Add(menu);

        var tools = new TableLayoutPanel { Dock = DockStyle.Top, Height = 100, Padding = new Padding(4), ColumnCount = 12, RowCount = 1, RightToLeft = RightToLeft.Yes };
        for (int i = 0; i < 12; i++) tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 12));
        tools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        void Tool(string text, Action act)
        {
            var b = new Button { Text = text, Dock = DockStyle.Fill, Margin = new Padding(2), BackColor = Color.White, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            b.Click += (s, e) => { act(); RefreshCash(); };
            tools.Controls.Add(b);
        }
        Tool("📦\nبطاقة صنف\nF12", () => Guard("items", () => new ItemForm().ShowDialog()));
        Tool("🛒\nمشتريات (إرجاع)\nF1", () => Guard("purchase", () => new InvoiceForm("شراء").ShowDialog()));
        Tool("🧾\nمبيعات\nF2", () => Guard("sales", () => new InvoiceForm("بيع").ShowDialog()));
        Tool("📄\nت.المبيعات\nF3", () => Guard("reports", () => new ReportForm().ShowDialog()));
        Tool("🌍\nمعاملات الاستيراد", () => new SimpleForm("bank_movements", "حركة المصارف").ShowDialog());
        Tool("👤\nبطاقة عميل", () => Guard("customers", () => new CustomerForm().ShowDialog()));
        Tool("💸\nالمصروفات", () => Guard("expenses", () => new ExpenseForm().ShowDialog()));
        Tool("🏢\nالأصول", () => new SimpleForm("assets", "الأصول").ShowDialog());
        Tool("🧑‍💼\nبطاقة موظف", () => new SimpleForm("employees", "بطاقة موظف").ShowDialog());
        Tool("🏦\nحركة المصارف", () => new SimpleForm("bank_movements", "حركة المصارف").ShowDialog());
        Tool("📊\nالتقرير العام", () => Guard("reports", () => new ReportForm().ShowDialog()));
        Tool("📈\nكشف مبيعات", () => Guard("reports", () => new ReportForm().ShowDialog()));
        Controls.Add(tools); tools.BringToFront();

        var big = new TableLayoutPanel { Dock = DockStyle.Top, Height = 92, Padding = new Padding(4), ColumnCount = 2, RowCount = 1, RightToLeft = RightToLeft.Yes };
        big.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        big.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        big.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var pos = new Button { Text = "نقطة بيع", Image = CircleIcon(Color.FromArgb(31,168,74)), TextImageRelation = TextImageRelation.ImageBeforeText, Dock = DockStyle.Fill, Margin = new Padding(3), Font = new Font("Segoe UI", 20, FontStyle.Bold), BackColor = Color.White };
        var ret = new Button { Text = "نقطة ترجيع", Image = CircleIcon(Color.FromArgb(224,32,32)), TextImageRelation = TextImageRelation.ImageBeforeText, Dock = DockStyle.Fill, Margin = new Padding(3), Font = new Font("Segoe UI", 20, FontStyle.Bold), BackColor = Color.White };
        pos.Click += (s, e) => { Guard("pos", () => new PosForm("نقطة بيع").ShowDialog()); RefreshCash(); };
        ret.Click += (s, e) => { Guard("returns", () => new PosForm("ترجيع").ShowDialog()); RefreshCash(); };
        big.Controls.Add(pos, 0, 0); big.Controls.Add(ret, 1, 0);
        Controls.Add(big); big.BringToFront();

        var hero = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(0, 90, 200) };
        var c1 = new Label { Text = "التاجر | AL TAJER", Font = new Font("Segoe UI", 26, FontStyle.Bold), ForeColor = Color.Yellow, Dock = DockStyle.Top, Height = 72, TextAlign = ContentAlignment.MiddleCenter };
        var c2 = new Label { Text = "AL TAJER", Font = new Font("Segoe UI", 22, FontStyle.Bold), ForeColor = Color.Red, Dock = DockStyle.Top, Height = 58, TextAlign = ContentAlignment.MiddleCenter };
        var c3 = new Label { Text = "منظومة التاجر للمبيعات والمخزون والحسابات", Font = new Font("Segoe UI", 22, FontStyle.Bold), ForeColor = Color.White, Dock = DockStyle.Top, Height = 66, TextAlign = ContentAlignment.MiddleCenter };
        var c4 = new Label { Text = Program.Version, Font = new Font("Segoe UI", 13, FontStyle.Bold), ForeColor = Color.Yellow, Dock = DockStyle.Top, Height = 40, TextAlign = ContentAlignment.MiddleCenter };
        cash = new Label { Dock = DockStyle.Top, Height = 50, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Font = new Font("Segoe UI", 14, FontStyle.Bold) };
        // محاذاة النص في منتصف الشاشة الزرقاء من كل الاتجاهات
        var center = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, RightToLeft = RightToLeft.No };
        center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        center.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        foreach (var h in new[] { 80, 64, 74, 54, 44 }) center.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
        center.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        foreach (var l in new[] { c1, c2, c3, cash, c4 }) { l.Dock = DockStyle.Fill; }
        center.Controls.Add(c1, 0, 1); center.Controls.Add(c2, 0, 2);
        center.Controls.Add(c3, 0, 3); center.Controls.Add(cash, 0, 4);
        center.Controls.Add(c4, 0, 5);
        hero.Controls.Add(center);
        Controls.Add(hero); hero.BringToFront();
        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.F12) Guard("items", () => new ItemForm().ShowDialog());
            if (e.KeyCode == Keys.F1) Guard("purchase", () => new InvoiceForm("شراء").ShowDialog());
            if (e.KeyCode == Keys.F2) Guard("sales", () => new InvoiceForm("بيع").ShowDialog());
            RefreshCash();
        };
        RefreshCash();
    }
    static void Guard(string perm, Action act)
    {
        if (!Db.Can(perm)) { MessageBox.Show("ليس لديك صلاحية الوصول إلى هذه الوظيفة", "الصلاحيات", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        act();
    }
    static Bitmap CircleIcon(Color color)
    {
        var bmp = new Bitmap(48, 48);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, 2, 2, 44, 44);
        using var pen = new Pen(Color.White, 5);
        g.DrawLines(pen, new[] { new Point(14, 25), new Point(22, 33), new Point(35, 16) });
        return bmp;
    }
    void RefreshCash()
    {
        var c = Db.Cash();
        cash.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "الخزينة: أول مدة {0:0.000} | حركة {1:0.000} | رصيد حالي {2:0.000}", c.opening, c.movement, c.closing);
    }
}
