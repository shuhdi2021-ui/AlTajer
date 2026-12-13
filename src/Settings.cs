using System.Data;

static class Perms
{
    public static readonly (string code, string label)[] All =
    {
        ("items","الأصناف"),("customers","العملاء والموردون"),("purchase","الشراء"),
        ("sales","البيع"),("pos","نقطة البيع"),("returns","الترجيع"),
        ("expenses","المصروفات"),("vouchers","السندات"),("reports","التقارير"),
        ("profit","الأرباح والأرصدة"),("print","الطباعة"),("delete","الحذف"),
        ("settings","الإعدادات"),("users","إدارة المستخدمين")
    };
    public static readonly Dictionary<string, string> Roles = new()
    {
        ["المدير العام"] = "*",
        ["مدير الحسابات"] = "items,customers,purchase,sales,expenses,vouchers,reports,profit,print",
        ["المحاسب"] = "customers,expenses,vouchers,reports,print",
        ["أمين المخزن"] = "items,purchase,reports,print",
        ["الكاشير"] = "pos,returns,print",
        ["المشرف"] = "items,customers,sales,pos,returns,reports,print",
        ["مخصص"] = ""
    };
}

class SettingsForm : Form
{
    Dictionary<string, TextBox> boxes = new();
    public SettingsForm()
    {
        Text = "إعدادات منظومة التاجر"; Width = 900; Height = 720;
        MinimumSize = new Size(760, 560); RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        var fields = new[]
        {
            ("company_name","اسم المحل / الشركة"),("company_phone","رقم هاتف المحل"),
            ("company_address","عنوان المحل"),("currency","عملة التعامل"),
            ("tax_pct","\u202Bنسبة الضريبة %\u202C"),("invoice_prefix","بداية رقم الفاتورة"),
            ("thermal_printer","الطابعة الحرارية"),("a4_printer","طابعة الفواتير الكبيرة"),
            ("cash_opening","المبلغ الموجود في الخزينة عند البدء")
        };
        foreach (var f in fields) boxes[f.Item1] = Lay.Tb(Db.GetSetting(f.Item1));
        var top = new Panel { Dock = DockStyle.Fill };
        top.Controls.Add(Lay.WithSide(Lay.Fields(fields.Select(f => (f.Item2, (Control)boxes[f.Item1])).ToArray()), Lay.SideButtons(
            ("💾 حفظ الإعدادات", (s, e) =>
            {
                if (!decimal.TryParse(boxes["tax_pct"].Text, out var tp) || tp < 0 || tp > 100)
                { MessageBox.Show("نسبة الضريبة يجب أن تكون بين 0 و 100، و0 تعني بلا ضريبة"); return; }
                if (!decimal.TryParse(boxes["cash_opening"].Text, out var co) || co < 0)
                { MessageBox.Show("المبلغ الموجود في الخزينة عند البدء يجب أن يكون صفراً أو أكثر"); return; }
                if (boxes["currency"].Text != Db.GetSetting("currency"))
                    Db.SetSetting("currency_user_set", "1"); // اختيار صريح لا يُرحَّل لاحقاً
                foreach (var kv in boxes) Db.SetSetting(kv.Key, kv.Value.Text);
                Db.Audit("تعديل الإعدادات", "");
                MessageBox.Show("تم حفظ الإعدادات وتطبيقها ✔");
            }),
            ("💾 نسخ احتياطي", (s, e) =>
            {
                using var d = new SaveFileDialog { Filter = "قاعدة بيانات|*.db", FileName = "altajer-backup.db" };
                if (d.ShowDialog() == DialogResult.OK) { Db.Backup(d.FileName); MessageBox.Show("تم النسخ الاحتياطي ✔"); }
            }),
            ("♻ استعادة نسخة", (s, e) =>
            {
                using var d = new OpenFileDialog { Filter = "قاعدة بيانات|*.db" };
                if (d.ShowDialog() == DialogResult.OK &&
                    MessageBox.Show("استبدال البيانات الحالية بالنسخة المختارة؟", "تأكيد",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                string bk = Path.Combine(Db.DirPath, "قبل-الاستعادة-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".db");
                Db.Backup(bk);
                Db.Restore(d.FileName);
                MessageBox.Show("تمت الاستعادة ✔\nحُفظت بياناتك الحالية أولاً في:\n" + bk + "\nأعد تشغيل البرنامج");
            }
            }),
            ("📜 سجل التدقيق", (s, e) => ItemForm.ShowTable("سجل العمليات والتدقيق",
                Db.Table("SELECT ts الوقت,user_name المستخدم,action العملية,detail التفاصيل FROM audit_log ORDER BY id DESC LIMIT 500"))),
            ("👥 المستخدمون", (s, e) => new UsersForm().ShowDialog()))));
        var info = new Label
        {
            Dock = DockStyle.Bottom, Height = 44, TextAlign = ContentAlignment.MiddleCenter,
            Text = "قاعدة البيانات: " + Db.DbPath
        };
        Controls.Add(top); Controls.Add(info);
    }
}

class UsersForm : Form
{
    DataGridView grid; TextBox name, pass; ComboBox role;
    Dictionary<string, CheckBox> checks = new();
    public UsersForm()
    {
        Text = "المستخدمون والصلاحيات"; Width = 1050; Height = 780;
        MinimumSize = new Size(820, 580); RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        name = Lay.Tb(); pass = Lay.Tb();
        role = Lay.Cb(Perms.Roles.Keys.ToArray());
        role.SelectedIndexChanged += (s, e) =>
        {
            string p = Perms.Roles[role.Text];
            foreach (var kv in checks) kv.Value.Checked = p == "*" || p.Split(',').Contains(kv.Key);
        };
        var split = new SplitContainer { Dock = DockStyle.Fill, RightToLeft = RightToLeft.No };
        Load += (s, e) => { try { split.SplitterDistance = Math.Max(320, ClientSize.Width * 48 / 100); } catch { } };
        var left = new Panel { Dock = DockStyle.Fill };
        var permPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), AutoScroll = true };
        foreach (var p in Perms.All)
        {
            var c = new CheckBox { Text = p.label, Width = 210, Height = 36, Checked = true };
            checks[p.code] = c; permPanel.Controls.Add(c);
        }
        left.Controls.Add(permPanel);
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(Lay.WithSide(Lay.Fields(("اسم المستخدم", name), ("كلمة المرور", pass), ("الدور", role)), Lay.SideButtons(
            ("➕ إضافة/تعديل", (s, e) =>
            {
                if (name.Text.Trim() == "") { MessageBox.Show("اكتب اسم المستخدم"); return; }
                if (name.Text.Trim() == "مدير") { MessageBox.Show("حساب المدير الرئيسي محمي"); return; }
                bool exists = Db.Scalar("SELECT COUNT(*) FROM users WHERE name=$0", name.Text.Trim()) > 0;
                if (!exists && pass.Text == "") { MessageBox.Show("اكتب كلمة مرور للمستخدم الجديد"); return; }
                string perms = string.Join(",", checks.Where(kv => kv.Value.Checked).Select(kv => kv.Key));
                if (pass.Text == "") // تعديل بلا تغيير كلمة المرور الحالية
                    Db.Exec(@"UPDATE users SET role=$0,permissions=$1,active=1 WHERE name=$2",
                        role.Text, perms, name.Text.Trim());
                else
                    Db.Exec(@"INSERT INTO users(name,password,role,permissions,active) VALUES($0,$1,$2,$3,1)
                        ON CONFLICT(name) DO UPDATE SET password=excluded.password,role=excluded.role,
                        permissions=excluded.permissions,active=1",
                        name.Text.Trim(), Db.HashPassword(name.Text.Trim(), pass.Text), role.Text, perms);
                Db.Audit("إضافة/تعديل مستخدم", name.Text); LoadGrid();
            }),
            ("⛔ تعطيل", (s, e) => Toggle(0)),
            ("✔ تفعيل", (s, e) => Toggle(1)))));
        split.Panel1.Controls.Add(left); split.Panel2.Controls.Add(right);
        grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Bottom; grid.Height = 200;
        grid.CellClick += (s, e) =>
        {
            if (e.RowIndex >= 0) name.Text = grid.Rows[e.RowIndex].Cells[1].Value?.ToString() ?? "";
        };
        Controls.Add(split); Controls.Add(grid);
        LoadGrid();
    }
    void Toggle(int active)
    {
        if (name.Text == "مدير") { MessageBox.Show("حساب المدير الرئيسي محمي"); return; }
        Db.Exec("UPDATE users SET active=$0 WHERE name=$1", active, name.Text);
        Db.Audit(active == 1 ? "تفعيل مستخدم" : "تعطيل مستخدم", name.Text);
        LoadGrid();
    }
    void LoadGrid() => grid.DataSource = Db.Table(
        "SELECT id الرقم,name المستخدم,role الدور,permissions الصلاحيات,active مفعّل FROM users ORDER BY id");
}

class VoucherForm : Form
{
    ComboBox kind, party, method; TextBox amount, notes; DataGridView grid;
    public VoucherForm()
    {
        Text = "سندات القبض والصرف"; Width = 950; Height = 680;
        MinimumSize = new Size(780, 540); RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        kind = Lay.Cb("سند قبض من عميل", "سند صرف لمورد");
        kind.SelectedIndexChanged += (s, e) => LoadParties();
        party = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        method = Lay.Cb("نقدي", "بطاقة", "شيك", "تحويل");
        amount = Lay.Tb(); notes = Lay.Tb();
        var top = new Panel { Dock = DockStyle.Top, Height = 230 };
        top.Controls.Add(Lay.WithSide(Lay.Fields(
            ("نوع السند", kind), ("الحساب", party), ("المبلغ", amount),
            ("طريقة الدفع", method), ("البيان", notes)), Lay.SideButtons(("💾 حفظ السند", (s, e) =>
        {
            if (party.SelectedItem is not ComboItem ci) return;
            bool receipt = kind.Text.StartsWith("سند قبض");
            try
            {
                Db.AddVoucher(receipt ? "عميل" : "مورد", ci.Id, Ui.NumD(amount), method.Text,
                    receipt ? "قبض" : "صرف", notes.Text);
                MessageBox.Show("تم حفظ السند ✔"); LoadGrid();
            }
            catch (Exception ex) { MessageBox.Show(Ui.Err(ex), "التاجر", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }))));
        grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Fill;
        Controls.Add(grid); Controls.Add(top);
        LoadParties(); LoadGrid();
    }
    void LoadParties()
    {
        party.Items.Clear();
        string table = kind.Text.StartsWith("سند قبض") ? "customers" : "suppliers";
        foreach (DataRow r in Db.Table($"SELECT id,name FROM {table}").Rows)
            party.Items.Add(new ComboItem(Convert.ToInt64(r["id"]), r["name"].ToString()));
        if (party.Items.Count > 0) party.SelectedIndex = 0;
    }
    void LoadGrid() => grid.DataSource = Db.Table(
        "SELECT doc_date التاريخ,account_kind الحساب,amount المبلغ,method الطريقة,ref المرجع,direction الاتجاه FROM payments ORDER BY id DESC LIMIT 200");
}

class MaintenanceForm : Form
{
    public MaintenanceForm()
    {
        Text = "خدمات الصيانة"; Width = 820; Height = 560; MinimumSize = new Size(680, 480);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 12, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        var info = new Label
        {
            Dock = DockStyle.Top, Height = 90, TextAlign = ContentAlignment.MiddleCenter,
            Text = "قاعدة البيانات:\n" + Db.DbPath
        };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            Padding = new Padding(30), WrapContents = false
        };
        void Add(string text, EventHandler click)
        {
            var b = new Button { Text = text, Width = 420, Height = 58 };
            b.Click += click; buttons.Controls.Add(b);
        }
        Add("💾 نسخ احتياطي لقاعدة البيانات", (s, e) =>
        {
            using var d = new SaveFileDialog { Filter = "قاعدة بيانات|*.db", FileName = "altajer-backup.db" };
            if (d.ShowDialog() == DialogResult.OK) { Db.Backup(d.FileName); MessageBox.Show("تم النسخ الاحتياطي ✔"); }
        });
        Add("♻ استعادة نسخة احتياطية", (s, e) =>
        {
            using var d = new OpenFileDialog { Filter = "قاعدة بيانات|*.db" };
            if (d.ShowDialog() == DialogResult.OK &&
                MessageBox.Show("استبدال البيانات الحالية بالنسخة المختارة؟", "تأكيد",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                string bk = Path.Combine(Db.DirPath, "قبل-الاستعادة-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".db");
                Db.Backup(bk);
                Db.Restore(d.FileName);
                MessageBox.Show("تمت الاستعادة ✔\nحُفظت بياناتك الحالية أولاً في:\n" + bk + "\nأعد تشغيل البرنامج");
            }
        });
        Add("🧹 صيانة وتنظيف قاعدة البيانات", (s, e) =>
        {
            Db.Exec("VACUUM"); Db.Exec("ANALYZE"); Db.Audit("صيانة قاعدة البيانات", "");
            MessageBox.Show("تمت صيانة قاعدة البيانات ✔");
        });
        Add("📜 سجل العمليات والتدقيق", (s, e) => ItemForm.ShowTable("سجل العمليات والتدقيق",
            Db.Table("SELECT ts الوقت,user_name المستخدم,action العملية,detail التفاصيل FROM audit_log ORDER BY id DESC LIMIT 500")));
        Add("🔍 فحص سلامة قاعدة البيانات", (s, e) =>
        {
            var dt = Db.Table("PRAGMA integrity_check");
            string result = dt.Rows.Count > 0 ? dt.Rows[0][0].ToString() : "";
            Db.Audit("فحص قاعدة البيانات", result);
            MessageBox.Show(result == "ok" ? "قاعدة البيانات سليمة ✔" : "وجد الفحص مشكلات:\n" + result,
                "فحص قاعدة البيانات");
        });
        Add("🛠 إصلاح قاعدة البيانات", (s, e) =>
        {
            if (MessageBox.Show("سيتم إنشاء نسخة احتياطية أولاً ثم الإصلاح الآمن. متابعة؟", "تأكيد",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            string bk = Path.Combine(Db.DirPath, "قبل-الإصلاح-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".db");
            Db.Backup(bk);
            Db.Exec("REINDEX"); Db.Exec("VACUUM"); Db.Exec("ANALYZE");
            Db.Audit("إصلاح قاعدة البيانات", bk);
            MessageBox.Show("تم الإصلاح الآمن ✔\nالنسخة الاحتياطية: " + bk);
        });
        Add("🧹 تنظيف الملفات المؤقتة", (s, e) =>
        {
            int n = 0;
            foreach (var f in Directory.GetFiles(Db.DirPath, "*.tmp"))
            { try { File.Delete(f); n++; } catch { } }
            Db.Audit("تنظيف ملفات مؤقتة", n.ToString());
            MessageBox.Show($"تم تنظيف {n} ملف مؤقت ✔ دون المساس بقاعدة البيانات");
        });
        Add("ℹ معلومات النظام", (s, e) =>
        {
            var fi = new FileInfo(Db.DbPath);
            MessageBox.Show(
                "منظومة التاجر للمبيعات والمخزون والحسابات – إصدار 2026م\n" +
                "قاعدة البيانات: " + Db.DbPath + "\n" +
                "حجمها: " + (fi.Exists ? (fi.Length / 1024) + " كيلوبايت" : "غير موجودة") + "\n" +
                "آخر نسخ احتياطي مسجل في سجل العمليات",
                "معلومات النظام");
        });
        Controls.Add(buttons); Controls.Add(info);
    }
}

class AboutForm : Form
{
    public AboutForm()
    {
        Text = "حول المنظومة"; Width = 760; Height = 560; MinimumSize = new Size(620, 460);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 13, FontStyle.Bold); BackColor = Color.FromArgb(0, 90, 180);
        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White,
            Padding = new Padding(30), RightToLeft = RightToLeft.No
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var h in new[] { 90, 70, 60, 60, 50 }) card.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
        Label L(string t, int size, Color c) => new()
        {
            Text = t, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", size, FontStyle.Bold), ForeColor = c
        };
        card.Controls.Add(L("التاجر | AL TAJER\nمنظومة التاجر للمبيعات والمخزون والحسابات – إصدار 2026م", 16, Color.FromArgb(8, 43, 107)), 0, 0);
        card.Controls.Add(L("تصميم وتطوير شُهدي حيدر", 18, Color.FromArgb(6, 72, 61)), 0, 1);
        card.Controls.Add(L("المطوّر: شُهدي حيدر", 15, Color.Black), 0, 2);
        var phone = new LinkLabel
        {
            Text = "00249928251520", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 17, FontStyle.Bold), LinkColor = Color.FromArgb(0, 90, 180)
        };
        phone.Click += (s, e) =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("tel:+249928251520") { UseShellExecute = true }); }
            catch { Clipboard.SetText("00249928251520"); MessageBox.Show("تم نسخ رقم التواصل ✔"); }
        };
        card.Controls.Add(phone, 0, 3);
        card.Controls.Add(L("للتواصل والدعم الفني", 12, Color.Gray), 0, 4);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3, RightToLeft = RightToLeft.No };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 640));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 400));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        root.Controls.Add(card, 1, 1);
        Controls.Add(root);
    }
}

class WarehouseForm : Form
{
    public WarehouseForm()
    {
        Text = "المخزن"; Width = 1000; Height = 640; MinimumSize = new Size(760, 480);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 12, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        var grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Fill;
        void Load() => grid.DataSource = Db.Table(
            @"SELECT i.name الصنف,i.barcode الباركود,i.base_unit الوحدة,
              COALESCE(b.qty,0) الرصيد_الحالي,i.cost التكلفة,i.price_retail سعر_البيع
              FROM items i LEFT JOIN stock_balances b ON b.item_id=i.id AND b.warehouse_id=1
              ORDER BY i.name");
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 60, Padding = new Padding(8) };
        var name = new TextBox { Width = 240 };
        var add = new Button { Text = "➕ إضافة مخزن", Width = 180, Height = 42 };
        add.Click += (s, e) =>
        {
            if (name.Text.Trim() == "") { MessageBox.Show("اكتب اسم المخزن"); return; }
            Db.Exec("INSERT OR IGNORE INTO warehouses(name) VALUES($0)", name.Text.Trim());
            MessageBox.Show("تمت إضافة المخزن ✔"); name.Clear();
        };
        var list = new Button { Text = "📋 قائمة المخازن", Width = 180, Height = 42 };
        list.Click += (s, e) => ItemForm.ShowTable("المخازن",
            Db.Table("SELECT id الرقم,name اسم_المخزن FROM warehouses ORDER BY id"));
        bar.Controls.AddRange(new Control[] { new Label { Text = "اسم مخزن جديد", AutoSize = true }, name, add, list });
        Controls.Add(grid); Controls.Add(bar); Load();
    }
}
