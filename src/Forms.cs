using System.Data;

static class Lay
{
    public static Form Base(string title, int w = 1200, int h = 760)
    {
        return new Form
        {
            Text = title, Width = w, Height = h, MinimumSize = new Size(860, 560),
            RightToLeft = RightToLeft.Yes, RightToLeftLayout = false,
            StartPosition = FormStartPosition.CenterScreen,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            BackColor = Color.FromArgb(233, 233, 233), AutoScroll = true
        };
    }
    public static TableLayoutPanel Fields(params (string label, Control ctl)[] rows)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = rows.Length, Padding = new Padding(8), AutoScroll = true, RightToLeft = RightToLeft.No };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 235));
        for (int i = 0; i < rows.Length; i++)
        {
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            var l = new Label { Text = rows[i].label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Margin = new Padding(4) };
            rows[i].ctl.Dock = DockStyle.Fill; rows[i].ctl.Margin = new Padding(4);
            t.Controls.Add(rows[i].ctl, 0, i);
            t.Controls.Add(l, 1, i);
        }
        return t;
    }
    public static FlowLayoutPanel SideButtons(params (string text, EventHandler click)[] btns)
    {
        var p = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            Padding = new Padding(8), WrapContents = false, AutoScroll = true
        };
        foreach (var (text, click) in btns)
        {
            var b = new Button { Text = text, Width = 172, Height = 50, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
            b.Click += click; p.Controls.Add(b);
        }
        return p;
    }
    // الحقول والأزرار الجانبية في عمودين محجوزين: لا يطفو أيٌّ منهما فوق الآخر مهما تغيّر حجم النافذة
    public static TableLayoutPanel WithSide(Control main, Control side)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, RightToLeft = RightToLeft.No };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 235));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.Dock = DockStyle.Fill; main.Dock = DockStyle.Fill;
        t.Controls.Add(main, 0, 0); t.Controls.Add(side, 1, 0);
        return t;
    }
    public static TextBox Tb(string val = "") => new() { Text = val, RightToLeft = RightToLeft.No, TextAlign = HorizontalAlignment.Right };
    public static ComboBox Cb(params string[] items)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        c.Items.AddRange(items); if (items.Length > 0) c.SelectedIndex = 0;
        return c;
    }
}

class ItemForm : Form
{
    DataGridView grid; long selId;
    TextBox code, name, alt, barcode, cost, profit, retail, w1, w2, min, retval, subunit, pack, subbarcode, subprice, search;
    ComboBox unit;
    public ItemForm()
    {
        var b = Lay.Base("بطاقة صنف", 1250, 780);
        Text = b.Text; Width = b.Width; Height = b.Height; MinimumSize = b.MinimumSize;
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        code = Lay.Tb(); name = Lay.Tb(); alt = Lay.Tb(); barcode = Lay.Tb();
        unit = Lay.Cb("قطعة", "دستة", "رزمة", "صندوق", "علبة", "كرت", "كرتونة");
        cost = Lay.Tb("0"); profit = Lay.Tb("0"); retail = Lay.Tb("0");
        w1 = Lay.Tb("0"); w2 = Lay.Tb("0"); min = Lay.Tb("0"); retval = Lay.Tb("0");
        subunit = Lay.Tb("علبة"); pack = Lay.Tb("12"); subbarcode = Lay.Tb(); subprice = Lay.Tb("0");
        search = Lay.Tb(); search.TextChanged += (s, e) => LoadGrid();

        var top = new Panel { Dock = DockStyle.Fill };
        var fields = Lay.Fields(
            ("رقم الصنف", code), ("الاسم", name), ("اسم آخر", alt), ("الباركود", barcode),
            ("الوحدة الأساسية", unit), ("سعر الشراء/التكلفة", cost), ("نسبة الربح %", profit),
            ("سعر البيع قطاعي", retail), ("سعر جملة 1", w1), ("سعر جملة 2", w2),
            ("الحد الأدنى", min), ("قيمة الإرجاع", retval), ("وحدة فرعية", subunit),
            ("عبوة الفرعية", pack), ("باركود الفرعية", subbarcode), ("سعر بيع الفرعية", subprice),
            ("بحث جزئي بالاسم", search));
        top.Controls.Add(Lay.WithSide(fields, Lay.SideButtons(
            ("💾 حفظ", Save), ("🗑 حذف الصنف", Delete),
            ("📊 حركة الصنف", (s, e) => { if (selId > 0) ShowTable("تفاصيل حركة الصنف",
                Db.Table("SELECT doc_date التاريخ,kind نوع_الحركة,ref المرجع,qty الكمية FROM stock_movements WHERE item_id=$0", selId)); }),
            ("🏷 طباعة الباركود", (s, e) =>
            {
                if (selId == 0) return;
                var dt = Db.Table("SELECT name,barcode,price_retail FROM items WHERE id=$0", selId);
                Ui.PrintText("ملصق باركود", $"{dt.Rows[0]["name"]}\n||||| || |||||\n{dt.Rows[0]["barcode"]}\nالسعر {Convert.ToDouble(dt.Rows[0]["price_retail"]):0.000}", true);
            }))));
        grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Bottom; grid.Height = 180;
        grid.CellClick += (s, e) =>
        {
            if (e.RowIndex < 0) return;
            selId = Convert.ToInt64(grid.Rows[e.RowIndex].Cells[0].Value);
            var dt = Db.Table("SELECT * FROM items WHERE id=$0", selId);
            if (dt.Rows.Count == 0) return;
            var r = dt.Rows[0];
            code.Text = r["code"]?.ToString() ?? ""; name.Text = r["name"]?.ToString() ?? "";
            alt.Text = r["alt_name"]?.ToString() ?? ""; barcode.Text = r["barcode"]?.ToString() ?? "";
            unit.Text = r["base_unit"]?.ToString() ?? "قطعة";
            cost.Text = Db.Dec(r["cost"]).ToString("0.000"); retail.Text = Db.Dec(r["price_retail"]).ToString("0.000");
            w1.Text = Db.Dec(r["price_wholesale1"]).ToString("0.000"); w2.Text = Db.Dec(r["price_wholesale2"]).ToString("0.000");
            profit.Text = Db.Dec(r["profit_pct"]).ToString("0.###"); min.Text = Db.Dec(r["min_qty"]).ToString("0.###");
            retval.Text = Db.Dec(r["return_value"]).ToString("0.000");
        };
        Controls.Add(top); Controls.Add(grid);
        LoadGrid();
    }
    void Save(object s, EventArgs e)
    {
        try
        {
            if (name.Text.Trim() == "") { MessageBox.Show("اكتب اسم الصنف"); return; }
            if (Ui.NumD(cost) < 0 || Ui.NumD(retail) < 0 || Ui.NumD(w1) < 0 || Ui.NumD(w2) < 0)
            { MessageBox.Show("الأسعار والتكلفة لا تكون سالبة"); return; }
            long id;
            if (selId > 0 && Db.Scalar("SELECT COUNT(*) FROM items WHERE id=$0", selId) > 0)
            {
                Db.Exec(@"UPDATE items SET code=$0,name=$1,alt_name=$2,base_unit=$3,barcode=$4,cost=$5,
                    price_retail=$6,price_wholesale1=$7,price_wholesale2=$8,profit_pct=$9,min_qty=$10,
                    return_value=$11 WHERE id=$12",
                    code.Text, name.Text.Trim(), alt.Text, unit.Text, barcode.Text, Ui.NumD(cost), Ui.NumD(retail),
                    Ui.NumD(w1), Ui.NumD(w2), Ui.NumD(profit), Ui.NumD(min), Ui.NumD(retval), selId);
                Db.Exec("DELETE FROM item_units WHERE item_id=$0", selId);
                id = selId;
            }
            else
                id = Db.Insert(@"INSERT INTO items(code,name,alt_name,base_unit,barcode,cost,price_retail,
                    price_wholesale1,price_wholesale2,profit_pct,min_qty,return_value,active)
                    VALUES($0,$1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,1)",
                    code.Text, name.Text.Trim(), alt.Text, unit.Text, barcode.Text, Ui.NumD(cost), Ui.NumD(retail),
                    Ui.NumD(w1), Ui.NumD(w2), Ui.NumD(profit), Ui.NumD(min), Ui.NumD(retval));
            selId = id;
            Db.Exec("INSERT OR IGNORE INTO item_units(item_id,unit,barcode,pack_qty,sale_price) VALUES($0,$1,$2,1,$3)",
                id, unit.Text, barcode.Text == "" ? null : barcode.Text, Ui.NumD(retail));
            if (subunit.Text != "")
                Db.Exec("INSERT OR IGNORE INTO item_units(item_id,unit,barcode,pack_qty,sale_price) VALUES($0,$1,$2,$3,$4)",
                    id, subunit.Text, subbarcode.Text == "" ? null : subbarcode.Text, Ui.NumD(pack), Ui.NumD(subprice));
            MessageBox.Show("تم حفظ الصنف ✔"); LoadGrid();
        }
        catch (Exception ex) { MessageBox.Show(Ui.Err(ex)); }
    }
    void Delete(object s, EventArgs e)
    {
        if (selId == 0) return;
        if (!Db.Can("delete")) { MessageBox.Show("ليس لديك صلاحية الحذف"); return; }
        if (Db.Scalar("SELECT COUNT(*) FROM invoice_lines WHERE item_id=$0", selId) > 0
            || Db.Scalar("SELECT COUNT(*) FROM stock_movements WHERE item_id=$0", selId) > 0)
        { MessageBox.Show("لا يمكن حذف صنف له فواتير أو حركات مخزون"); return; }
        if (MessageBox.Show("حذف هذا الصنف نهائياً؟", "تأكيد", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Db.Exec("DELETE FROM item_units WHERE item_id=$0", selId);
        Db.Exec("DELETE FROM stock_balances WHERE item_id=$0", selId);
        Db.Exec("DELETE FROM items WHERE id=$0", selId); selId = 0; LoadGrid();
    }
    void LoadGrid()
    {
        grid.DataSource = Db.Table(@"SELECT i.id الرقم,i.name الاسم,i.barcode الباركود,i.base_unit الوحدة,
            i.cost التكلفة,i.price_retail قطاعي,i.price_wholesale1 جملة1,
            COALESCE((SELECT SUM(qty) FROM stock_balances WHERE item_id=i.id),0) الرصيد_الحالي
            FROM items i WHERE i.name LIKE $0 ORDER BY i.id", "%" + search.Text + "%");
    }
    public static void ShowTable(string title, DataTable dt)
    {
        var f = Lay.Base(title, 820, 520);
        var g = Ui.Grid(0, 0, 100, 100); g.Dock = DockStyle.Fill; g.DataSource = dt;
        f.Controls.Add(g); f.ShowDialog();
    }
}

class CustomerForm : Form
{
    DataGridView grid, supGrid;
    TextBox name, phone, email, address, region, gov, cls, open, limit, notes, sname, sphone, sopen;
    ComboBox type;
    public CustomerForm()
    {
        Text = "بطاقة عميل"; Width = 1200; Height = 800; MinimumSize = new Size(860, 580);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        name = Lay.Tb(); type = Lay.Cb("قطاعي", "جملة 1", "جملة 2");
        phone = Lay.Tb(); email = Lay.Tb(); address = Lay.Tb(); region = Lay.Tb();
        gov = Lay.Tb(); cls = Lay.Tb(); open = Lay.Tb("0"); limit = Lay.Tb("0"); notes = Lay.Tb();
        sname = Lay.Tb(); sphone = Lay.Tb(); sopen = Lay.Tb("0");

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        Load += (s, e) => { try { split.SplitterDistance = Math.Max(320, ClientSize.Height * 56 / 100); } catch { } };
        var top = new Panel { Dock = DockStyle.Fill };
        top.Controls.Add(Lay.WithSide(Lay.Fields(
            ("اسم العميل", name), ("نوع العميل", type), ("الهاتف", phone), ("الإيميل", email),
            ("العنوان", address), ("المنطقة", region), ("المحافظة", gov), ("التصنيف", cls),
            ("رصيد أول المدة", open), ("حد الائتمان", limit), ("ملاحظات", notes)), Lay.SideButtons(
            ("💾 حفظ عميل", (s, e) =>
            {
                if (name.Text.Trim() == "") { MessageBox.Show("اكتب اسم العميل"); return; }
                Db.Insert(@"INSERT INTO customers(name,type,phone,email,address,region,governorate,classification,
                    opening_balance,credit_limit,notes) VALUES($0,$1,$2,$3,$4,$5,$6,$7,$8,$9,$10)",
                    name.Text, type.Text, phone.Text, email.Text, address.Text, region.Text, gov.Text, cls.Text,
                    Ui.NumD(open), Ui.NumD(limit), notes.Text);
                LoadGrid();
            }),
            ("📋 كشف المدينين", (s, e) =>
            {
                var dt = Db.Table("SELECT id,name,type FROM customers");
                dt.Columns.Add("المستحق", typeof(decimal));
                foreach (DataRow r in dt.Rows) r["المستحق"] = Db.CustBalance(Convert.ToInt64(r["id"]));
                ItemForm.ShowTable("كشف المدينين", dt);
            }))));
        split.Panel1.Controls.Add(top);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3 };
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Fill;
        bottom.Controls.Add(grid);
        var supFields = Lay.Fields(("اسم المورد", sname), ("هاتف المورد", sphone), ("رصيد أول مدة المورد", sopen));
        var supPanel = new Panel { Dock = DockStyle.Fill };
        supPanel.Controls.Add(Lay.WithSide(supFields, Lay.SideButtons(("💾 حفظ مورد", (s, e) =>
        {
            if (sname.Text.Trim() == "") { MessageBox.Show("اكتب اسم المورد"); return; }
            Db.Insert("INSERT INTO suppliers(name,phone,opening_balance) VALUES($0,$1,$2)", sname.Text, sphone.Text, Ui.NumD(sopen));
            LoadGrid();
        }))));
        bottom.Controls.Add(supPanel);
        supGrid = Ui.Grid(0, 0, 100, 100); supGrid.Dock = DockStyle.Fill;
        bottom.Controls.Add(supGrid);
        split.Panel2.Controls.Add(bottom);
        Controls.Add(split);
        LoadGrid();
    }
    void LoadGrid()
    {
        var dt = Db.Table("SELECT id الرقم,name اسم_العميل,type النوع,phone الهاتف FROM customers ORDER BY id");
        dt.Columns.Add("الرصيد_الحالي", typeof(decimal));
        foreach (DataRow r in dt.Rows) r["الرصيد_الحالي"] = Db.CustBalance(Convert.ToInt64(r["الرقم"]));
        grid.DataSource = dt;
        var st = Db.Table("SELECT id الرقم,name اسم_المورد,phone الهاتف FROM suppliers ORDER BY id");
        st.Columns.Add("الرصيد_المستحق", typeof(decimal));
        foreach (DataRow r in st.Rows) r["الرصيد_المستحق"] = Db.SupBalance(Convert.ToInt64(r["الرقم"]));
        supGrid.DataSource = st;
    }
}

record ComboItem(long Id, string Text) { public override string ToString() => Text; }
record UnitItem(string Unit, decimal Pack, decimal Price) { public override string ToString() => $"{Unit} (عبوة {Pack})"; }

class InvoiceForm : Form
{
    string kind; List<Db.Line> lines = new();
    ComboBox party, item, unit, payMethod; TextBox qty, price, ldisc, disc, dpct, paid, notes;
    Label totals; DataGridView grid;
    public InvoiceForm(string kind)
    {
        this.kind = kind;
        Text = "فاتورة " + kind; Width = 1200; Height = 800; MinimumSize = new Size(860, 580);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        party = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (DataRow r in Db.Table(kind is "شراء" or "إرجاع شراء" ? "SELECT id,name FROM suppliers" : "SELECT id,name FROM customers").Rows)
            party.Items.Add(new ComboItem(Convert.ToInt64(r["id"]), r["name"].ToString()));
        if (party.Items.Count > 0) party.SelectedIndex = 0;
        item = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (DataRow r in Db.Table("SELECT id,name FROM items WHERE active=1").Rows)
            item.Items.Add(new ComboItem(Convert.ToInt64(r["id"]), r["name"].ToString()));
        item.SelectedIndexChanged += (s, e) => LoadUnits();
        unit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        unit.SelectedIndexChanged += (s, e) => UnitPrice();
        qty = Lay.Tb("1"); price = Lay.Tb("0"); ldisc = Lay.Tb("0");
        disc = Lay.Tb("0"); dpct = Lay.Tb("0"); paid = Lay.Tb("0"); notes = Lay.Tb();
        payMethod = Lay.Cb(new[] { "نقدي", "بطاقة", "شيك", "تحويل", "آجل" }); payMethod.SelectedIndex = 0;
        foreach (var t in new[] { disc, dpct, paid }) t.TextChanged += (s, e) => Calc();

        var split = new SplitContainer { Dock = DockStyle.Fill, RightToLeft = RightToLeft.No };
        Load += (s, e) => { try { split.SplitterDistance = Math.Max(340, ClientSize.Width * 52 / 100); } catch { } };
        grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Fill;
        split.Panel1.Controls.Add(grid);
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(Lay.WithSide(Lay.Fields(
            (kind is "شراء" or "إرجاع شراء" ? "المورد" : "العميل", party), ("الصنف", item), ("الوحدة", unit),
            ("الكمية", qty), ("السعر", price), ("خصم السطر ثابت", ldisc),
            ("خصم الفاتورة ثابت", disc), ("خصم %", dpct), ("المدفوع", paid), ("طريقة الدفع", payMethod), ("البيان", notes)), Lay.SideButtons(
            ("➕ إضافة سطر", (s, e) =>
            {
                if (item.SelectedItem is ComboItem ci && unit.SelectedItem is UnitItem ui)
                {
                    lines.Add(new Db.Line(ci.Id, ci.Text, ui.Unit, ui.Pack, Ui.NumD(qty), Ui.NumD(price), Ui.NumD(ldisc)));
                    Calc();
                }
            }),
            ("💾 حفظ/ترحيل F10", (s, e) => Save()),
            ("🖨 طباعة A4", (s, e) => Ui.PrintText("فاتورة " + kind,
                string.Join("\n", lines.Select(l => $"{l.Name}  {l.Qty} {l.Unit} × {l.Price:0.000} = {l.Qty * l.Price - l.LineDiscount:0.000}"))
                + "\n" + totals.Text, false)))));
        split.Panel2.Controls.Add(right);
        totals = new Label { Dock = DockStyle.Bottom, Height = 46, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 15, FontStyle.Bold) };
        Controls.Add(split); Controls.Add(totals);
        if (item.Items.Count > 0) item.SelectedIndex = 0;
        Calc();
        KeyPreview = true;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.F10) Save(); };
    }
    void LoadUnits()
    {
        unit.Items.Clear();
        if (item.SelectedItem is not ComboItem ci) return;
        foreach (DataRow r in Db.Table("SELECT unit,pack_qty,sale_price FROM item_units WHERE item_id=$0", ci.Id).Rows)
            unit.Items.Add(new UnitItem(r["unit"].ToString(), Db.Dec(r["pack_qty"]), Db.Dec(r["sale_price"])));
        if (unit.Items.Count > 0) unit.SelectedIndex = 0;
    }
    void UnitPrice()
    {
        if (item.SelectedItem is not ComboItem ci || unit.SelectedItem is not UnitItem ui) return;
        price.Text = (kind is "شراء" or "إرجاع شراء" ? Db.ScalarDec("SELECT cost FROM items WHERE id=$0", ci.Id) * ui.Pack : ui.Price).ToString("0.000");
    }
    void Calc()
    {
        var dt = new DataTable();
        dt.Columns.Add("الصنف"); dt.Columns.Add("الوحدة"); dt.Columns.Add("الكمية");
        dt.Columns.Add("السعر"); dt.Columns.Add("خصم_السطر"); dt.Columns.Add("القيمة");
        foreach (var l in lines) dt.Rows.Add(l.Name, l.Unit, l.Qty, l.Price.ToString("0.000"), l.LineDiscount.ToString("0.000"), (l.Qty * l.Price - l.LineDiscount).ToString("0.000"));
        grid.DataSource = dt;
        try
        {
            var c = Db.CalcInvoice(lines, Ui.NumD(disc), Ui.NumD(dpct), Ui.NumD(paid));
            totals.Text = $"الإجمالي {c.Total:0.000} | بعد الخصم {c.AfterDiscount:0.000}"
                + (c.TaxPctApplied > 0 ? $" | ضريبة {c.TaxPctApplied:0.##}% = {c.TaxAmount:0.000}" : "")
                + $" | الصافي {c.Net:0.000} | المتبقي {c.Remaining:0.000}";
        }
        catch (Exception ex) { totals.Text = lines.Count == 0 ? "أضف صنفاً" : Ui.Err(ex); }
    }
    void Save()
    {
        try
        {
            long? pid = party.SelectedItem is ComboItem ci ? ci.Id : null;
            bool supplierKind = kind is "شراء" or "إرجاع شراء";
            var r = Db.CreateInvoice(kind, supplierKind ? null : pid, supplierKind ? pid : null,
                lines, Ui.NumD(disc), Ui.NumD(dpct), Ui.NumD(paid), notes.Text, payMethod.Text);
            MessageBox.Show($"تم ترحيل الفاتورة {r.number}\n" + (r.tax > 0 ? $"الضريبة {r.tax:0.000}\n" : "") + $"الصافي {r.net:0.000} — المتبقي {r.remaining:0.000} ✔");
            lines.Clear(); Calc();
        }
        catch (Exception ex) { MessageBox.Show(Ui.Err(ex), "التاجر", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

class PosForm : Form
{
    string kind; List<Db.Line> lines = new(); List<Db.Line> suspended;
    ComboBox item, payMethod; TextBox barcode, dpct, paid, origInvoice;
    Label totalLbl, netLbl, remLbl, msg; DataGridView grid;
    public PosForm(string kind)
    {
        this.kind = kind;
        Text = kind == "ترجيع" ? "نقطة ترجيع — ارتجاع مبيعات" : "نقطة بيع";
        Width = 1250; Height = 800; MinimumSize = new Size(880, 580);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(216, 216, 216);

        var topBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(8) };
        barcode = new TextBox { Width = 200, BackColor = Color.Black, ForeColor = Color.White };
        barcode.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) Barcode(); };
        item = new ComboBox { Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (DataRow r in Db.Table("SELECT id,name FROM items WHERE active=1").Rows)
            item.Items.Add(new ComboItem(Convert.ToInt64(r["id"]), r["name"].ToString()));
        var add = new Button { Text = "➕ إضافة", Width = 130, Height = 40 };
        add.Click += (s, e) => { if (item.SelectedItem is ComboItem ci) AddItem(ci.Id); };
        topBar.Controls.AddRange(new Control[]
            { new Label { Text = "الباركود", AutoSize = true }, barcode,
              new Label { Text = "الصنف", AutoSize = true }, item, add });
        if (kind == "ترجيع")
        {
            // مرتجع البيع مرتبط بفاتورة البيع الأصلية: رقمها إلزامي ويُربط كل سطر بسطره الأصلي
            origInvoice = new TextBox { Width = 200 };
            topBar.Controls.AddRange(new Control[]
                { new Label { Text = "رقم فاتورة البيع الأصلية", AutoSize = true }, origInvoice });
        }

        var side = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = 300, FlowDirection = FlowDirection.TopDown,
            Padding = new Padding(10), WrapContents = false, AutoScroll = true
        };
        totalLbl = BigLabel(Color.Black, Color.Yellow);
        dpct = new TextBox { Text = "0", Width = 260 }; dpct.TextChanged += (s, e) => Calc();
        netLbl = BigLabel(Color.Black, Color.Yellow);
        var denoms = new FlowLayoutPanel { Width = 270, Height = 56 };
        foreach (var v in new[] { 100, 250, 500, 750 })
        {
            var b = new Button { Text = v.ToString(), Width = 60, Height = 48 }; int val = v;
            b.Click += (s, e) => { paid.Text = val.ToString(); Calc(); };
            denoms.Controls.Add(b);
        }
        paid = new TextBox { Text = "0", Width = 260 }; paid.TextChanged += (s, e) => Calc();
        payMethod = Lay.Cb(new[] { "نقدي", "بطاقة", "شيك", "تحويل" }); payMethod.SelectedIndex = 0; payMethod.Width = 260;
        remLbl = BigLabel(Color.Blue, Color.White);
        var save = new Button { Text = "ترحيل F5 / طباعة حرارية", Width = 260, Height = 56, BackColor = Color.FromArgb(31, 168, 74), ForeColor = Color.White };
        save.Click += (s, e) => Save();
        side.Controls.AddRange(new Control[]
        {
            new Label { Text = "الإجمالي", AutoSize = true }, totalLbl,
            new Label { Text = "الخصم % F7", AutoSize = true }, dpct,
            new Label { Text = "الصافي", AutoSize = true }, netLbl, denoms,
            new Label { Text = "المدفوع F4", AutoSize = true }, paid,
            new Label { Text = "طريقة الدفع", AutoSize = true }, payMethod,
            new Label { Text = "المتبقي", AutoSize = true }, remLbl, save
        });

        grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Fill;
        if (kind == "ترجيع") grid.DefaultCellStyle.BackColor = Color.Red;
        msg = new Label { Dock = DockStyle.Bottom, Height = 36, ForeColor = Color.DarkRed };
        Controls.Add(grid); Controls.Add(side); Controls.Add(topBar); Controls.Add(msg);
        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.F5) Save();
            if (e.KeyCode == Keys.F4) paid.Focus();
            if (e.KeyCode == Keys.F7) dpct.Focus();
            if (e.KeyCode == Keys.F9) Suspend();
            if (e.KeyCode == Keys.F12 && lines.Count > 0) { lines.RemoveAt(lines.Count - 1); Calc(); }
        };
        Calc(); barcode.Focus();
    }
    Label BigLabel(Color bg, Color fg) => new()
    {
        Width = 260, Height = 60, BackColor = bg, ForeColor = fg,
        Font = new Font("Segoe UI", 26, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Text = "0.000"
    };
    void Barcode()
    {
        var dt = Db.Table(@"SELECT i.id,i.name,u.unit,u.pack_qty,u.sale_price FROM items i
            LEFT JOIN item_units u ON u.item_id=i.id WHERE i.barcode=$0 OR u.barcode=$0", barcode.Text.Trim());
        if (dt.Rows.Count == 0) { msg.Text = "باركود غير موجود"; return; }
        var r = dt.Rows[0];
        lines.Add(new Db.Line(Convert.ToInt64(r["id"]), r["name"].ToString(),
            r["unit"]?.ToString() ?? "قطعة", r["pack_qty"] is DBNull ? 1m : Db.Dec(r["pack_qty"]),
            1m, r["sale_price"] is DBNull ? 0m : Db.Dec(r["sale_price"]), 0m));
        barcode.Clear(); Calc();
    }
    void AddItem(long id)
    {
        var dt = Db.Table("SELECT name,base_unit,price_retail FROM items WHERE id=$0", id);
        lines.Add(new Db.Line(id, dt.Rows[0]["name"].ToString(), dt.Rows[0]["base_unit"].ToString(),
            1m, 1m, Db.Dec(dt.Rows[0]["price_retail"]), 0m));
        Calc();
    }
    void Suspend()
    {
        if (suspended != null) { lines = suspended; suspended = null; msg.Text = "تم استدعاء الفاتورة المعلّقة"; }
        else { suspended = lines; lines = new(); msg.Text = "تم تعليق الفاتورة F9"; }
        Calc();
    }
    void Calc()
    {
        var dt = new DataTable();
        dt.Columns.Add("الصنف"); dt.Columns.Add("الوحدة"); dt.Columns.Add("الكمية");
        dt.Columns.Add("سعر_الوحدة"); dt.Columns.Add("القيمة");
        foreach (var l in lines) dt.Rows.Add(l.Name, l.Unit, l.Qty, l.Price.ToString("0.000"), (l.Qty * l.Price).ToString("0.000"));
        grid.DataSource = dt;
        try
        {
            var c = Db.CalcInvoice(lines, 0m, Ui.NumD(dpct), 0m);
            totalLbl.Text = c.Total.ToString("0.000"); netLbl.Text = c.Net.ToString("0.000");
            remLbl.Text = (Ui.NumD(paid) - c.Net).ToString("0.000");
            if (c.TaxPctApplied > 0) msg.Text = $"ضريبة {c.TaxPctApplied:0.##}% = {c.TaxAmount:0.000} ضمن الصافي";
        }
        catch (Exception ex)
        {
            totalLbl.Text = "0.000"; netLbl.Text = "0.000"; remLbl.Text = "0.000";
            if (lines.Count > 0) msg.Text = Ui.Err(ex);
        }
    }
    void Save()
    {
        try
        {
            long cashId = Db.ScalarLong("SELECT id FROM customers WHERE name='عميل نقدي'");
            decimal net = decimal.Parse(netLbl.Text);
            // المدفوع في نقطة البيع مبلغ مُستلم من الزبون والفرق باقٍ يُرد له، فالمُرحَّل لا يتجاوز الصافي
            decimal pay = kind == "ترجيع" ? net : Math.Min(Ui.NumD(paid) == 0 ? net : Ui.NumD(paid), net);
            var saveLines = lines;
            if (kind == "ترجيع")
            {
                if (string.IsNullOrWhiteSpace(origInvoice.Text))
                    throw new Exception("ادخل رقم فاتورة البيع الأصلية لربط المرتجع بسطرها الأصلي");
                // تحديد سطر البيع الأصلي صراحة: إن تكرر الصنف في الفاتورة الأصلية
                // بأسعار/تكاليف مختلفة يعرض للمستخدم اختيار السطر المقصود، لا اختيار تلقائي.
                var allocated = new Dictionary<long, decimal>();
                saveLines = lines.Select(l =>
                {
                    decimal need = l.Qty * l.Pack;
                    var cands = Db.ReturnCandidates(origInvoice.Text, l.ItemId, need)
                        .Where(c => c.RemainingBase - allocated.GetValueOrDefault(c.LineId) >= need).ToList();
                    if (cands.Count == 0)
                        throw new Exception("لا توجد كمية قابلة للإرجاع لهذا الصنف في الفاتورة الأصلية: " + l.Name);
                    var chosen = cands.Count == 1 ? cands[0] : ChooseOrigLine(l, cands);
                    allocated[chosen.LineId] = allocated.GetValueOrDefault(chosen.LineId) + need;
                    return l with { OrigInvoiceId = chosen.InvoiceId, OrigLineId = chosen.LineId };
                }).ToList();
            }
            // المرتجع لا يُمرَّر له «عميل نقدي»: Db يشتق عميله من فاتورة البيع الأصلية تلقائياً
            // (فاتورة باسم عميل ترتبط به، وفاتورة نقطة بيع ترتبط بعميلها النقدي الأصلي).
            var r = Db.CreateInvoice(kind, kind == "ترجيع" ? null : cashId, null, saveLines, 0m, Ui.NumD(dpct), pay, "", payMethod.Text);
            msg.Text = $"تم الترحيل {r.number} — الصافي {r.net:0.000} ✔";
            Ui.PrintText(kind == "ترجيع" ? "إيصال ارتجاع" : "إيصال بيع",
                $"رقم الفاتورة {r.number}\n" +
                string.Join("\n", lines.Select(l => $"{l.Name} × {l.Qty} = {l.Qty * l.Price:0.000}")) +
                $"\nالصافي {r.net:0.000}", true);
            lines.Clear(); paid.Text = "0"; Calc();
        }
        catch (Exception ex) { msg.Text = Ui.Err(ex); }
    }
    // اختيار صريح لسطر البيع الأصلي عند تكرار الصنف بأسعار/تكاليف مختلفة
    Db.ReturnCandidate ChooseOrigLine(Db.Line l, List<Db.ReturnCandidate> cands)
    {
        using var dlg = new Form
        {
            Text = "حدّد سطر البيع الأصلي — " + l.Name, Width = 640, Height = 380,
            RightToLeft = RightToLeft.Yes, StartPosition = FormStartPosition.CenterParent,
            Font = new Font("Segoe UI", 11, FontStyle.Bold)
        };
        var list = new ListBox { Dock = DockStyle.Fill };
        foreach (var c in cands)
            list.Items.Add($"سطر {c.LineId}: كمية مباعة {c.Qty:0.###} {c.Unit} (عبوة {c.Pack:0.###})، سعر {c.Price:0.000}، تكلفة تاريخية {c.Cost:0.000}، متبقٍ قابل للإرجاع {c.RemainingBase:0.###}");
        // بلا أي تحديد تلقائي: المستخدم يختار السطر بنفسه، والاعتماد معطل حتى يختار
        list.SelectedIndex = -1;
        var ok = new Button { Text = "اعتماد هذا السطر", Dock = DockStyle.Bottom, Height = 48, DialogResult = DialogResult.OK, Enabled = false };
        list.SelectedIndexChanged += (s, e) => ok.Enabled = list.SelectedIndex >= 0;
        dlg.Controls.Add(list); dlg.Controls.Add(ok); dlg.AcceptButton = ok;
        if (dlg.ShowDialog(this) != DialogResult.OK || list.SelectedIndex < 0)
            throw new Exception("أُلغي المرتجع: لم يُحدَّد سطر البيع الأصلي المقصود");
        return cands[list.SelectedIndex];
    }
}

class ExpenseForm : Form
{
    DataGridView grid; TextBox type, amount, notes; ComboBox method; DateTimePicker date;
    public ExpenseForm()
    {
        Text = "المصروفات"; Width = 1050; Height = 680; MinimumSize = new Size(820, 540);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd" }; type = Lay.Tb("إيجار"); amount = Lay.Tb();
        method = Lay.Cb("نقدي", "آجل", "بطاقة", "شيك", "تحويل"); notes = Lay.Tb();
        var top = new Panel { Dock = DockStyle.Top, Height = 230 };
        top.Controls.Add(Lay.WithSide(Lay.Fields(
            ("التاريخ", date), ("النوع", type), ("المبلغ", amount),
            ("طريقة الدفع", method), ("البيان", notes)), Lay.SideButtons(("💾 حفظ مصروف", (s, e) =>
        {
            try
            {
                Db.AddExpense(type.Text, Ui.NumD(amount), method.Text,
                    date.Value.ToString("yyyy-MM-dd"), notes.Text);
                LoadGrid();
            }
            catch (Exception ex) { MessageBox.Show(Ui.Err(ex), "التاجر", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }))));
        grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Fill;
        Controls.Add(grid); Controls.Add(top);
        LoadGrid();
    }
    void LoadGrid() => grid.DataSource = Db.Table(
        "SELECT doc_date التاريخ,exp_type النوع,amount المبلغ,method الطريقة,notes البيان FROM expenses ORDER BY id DESC");
}

class ReportForm : Form
{
    DateTimePicker from, to; DataGridView grid; string lastText = "";
    public ReportForm()
    {
        Text = "التقرير العام / اليومي"; Width = 1050; Height = 700; MinimumSize = new Size(820, 540);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold); BackColor = Color.FromArgb(233, 233, 233);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(8) };
        from = new DateTimePicker { Width = 180, Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd" }; to = new DateTimePicker { Width = 180, Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd" };
        var show = new Button { Text = "عرض", Width = 110, Height = 42 };
        show.Click += (s, e) => LoadReport();
        var print = new Button { Text = "🖨 طباعة A4", Width = 140, Height = 42 };
        print.Click += (s, e) => Ui.PrintText("التقرير اليومي", lastText, false);
        var profit = new Button { Text = "ملخّص الربح", Width = 140, Height = 42 };
        profit.Click += (s, e) => { LoadReport(); Ui.PrintText("ملخّص الدخل والربح", lastText, false); };
        bar.Controls.AddRange(new Control[]
            { new Label { Text = "من", AutoSize = true }, from,
              new Label { Text = "إلى", AutoSize = true }, to, show, print, profit });
        grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Fill;
        Controls.Add(grid); Controls.Add(bar);
        LoadReport();
    }
    void LoadReport()
    {
        string f = from.Value.ToString("yyyy-MM-dd"), t = to.Value.ToString("yyyy-MM-dd");
        decimal Sum(string kind, string col = "net") =>
            Db.SumDec($"SELECT {col} FROM invoices WHERE kind=$0 AND doc_date BETWEEN $1 AND $2", kind, f, t);
        decimal sales = Sum("بيع") + Sum("نقطة بيع");
        decimal salesCost = Sum("بيع", "cost_total") + Sum("نقطة بيع", "cost_total");
        decimal returns = Sum("ترجيع"), retCost = Sum("ترجيع", "cost_total");
        decimal exp = Db.SumDec("SELECT amount FROM expenses WHERE doc_date BETWEEN $0 AND $1", f, t);
        decimal expCash = Db.SumDec("SELECT amount FROM expenses WHERE method='نقدي' AND doc_date BETWEEN $0 AND $1", f, t);
        decimal expBank = Db.SumDec("SELECT amount FROM expenses WHERE method IN('بطاقة','شيك','تحويل') AND doc_date BETWEEN $0 AND $1", f, t);
        decimal expCredit = Db.SumDec("SELECT amount FROM expenses WHERE method='آجل' AND doc_date BETWEEN $0 AND $1", f, t);
        decimal taxTotal = Db.SumDec("SELECT tax_amount FROM invoices WHERE doc_date BETWEEN $0 AND $1", f, t);
        var profit = Db.Profit(f, t); // الربح بلا ضريبة مبيعات محصلة
        decimal gross = profit.gross;
        decimal net = profit.net;
        var cash = Db.Cash(f, t);
        var dt = new DataTable(); dt.Columns.Add("نوع_الحركة"); dt.Columns.Add("القيمة");
        void Row(string k, decimal v) => dt.Rows.Add(k, v.ToString("0.000"));
        Row("مبيعات", sales); Row("مرتجعات مبيعات", returns);
        Row("مشتريات", Sum("شراء")); Row("مرتجع مشتريات", Sum("إرجاع شراء"));
        Row("مصروفات نقدية", expCash); Row("مصروفات بنكية", expBank); Row("مصروفات آجلة", expCredit);
        Row("إجمالي الضريبة", taxTotal); Row("ضريبة مبيعات محصلة (ليست إيراداً)", profit.taxSales); Row("ضريبة مرتجعات", profit.taxReturns); Row("صافي الحركة البنكية", Db.BankNet(f, t));
        Row("مجمل الربح", gross); Row("صافي الربح", net);
        Row("خزينة أول مدة", cash.opening); Row("صافي حركة النقدية", cash.movement);
        Row("خزينة آخر مدة", cash.closing);
        grid.DataSource = dt;
        lastText = string.Join("\n", dt.Rows.Cast<DataRow>().Select(r => $"{r[0]}: {r[1]}"));
    }
}

class SimpleForm : Form
{
    public SimpleForm(string table, string title)
    {
        Text = title;
        Width = 900; Height = 620; MinimumSize = new Size(760, 500);
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        StartPosition = FormStartPosition.CenterScreen; WindowState = FormWindowState.Maximized;
        Font = new Font("Segoe UI", 11, FontStyle.Bold);
        var fields = table switch
        {
            "employees" => new[] { ("name", "الاسم"), ("phone", "الهاتف"), ("job", "الوظيفة") },
            "assets" => new[] { ("name", "اسم الأصل"), ("value", "القيمة"), ("notes", "ملاحظات") },
            _ => new[] { ("bank_id", "رقم الحساب"), ("amount", "المبلغ"), ("kind", "النوع إيداع/سحب"), ("notes", "ملاحظات") }
        };
        var boxes = fields.ToDictionary(f => f.Item1, f => Lay.Tb());
        var top = new Panel { Dock = DockStyle.Top, Height = 200 };
        var fieldsPanel = Lay.Fields(fields.Select(f => (f.Item2, (Control)boxes[f.Item1])).ToArray());
        var grid = Ui.Grid(0, 0, 100, 100); grid.Dock = DockStyle.Fill;
        void Load()
        {
            var cols = string.Join(",", fields.Select(f => $"{f.Item1} AS [{f.Item2}]"));
            grid.DataSource = Db.Table($"SELECT id AS [الرقم],{cols} FROM {table} ORDER BY id DESC");
        }
        top.Controls.Add(Lay.WithSide(fieldsPanel, Lay.SideButtons(("💾 حفظ", (s, e) =>
        {
            foreach (var f in fields)
                if (f.Item1 is "value" or "amount" or "bank_id"
                    && !decimal.TryParse(boxes[f.Item1].Text, out _))
                { MessageBox.Show("قيمة رقمية غير صحيحة: " + f.Item2); return; }
            if (boxes[fields[0].Item1].Text.Trim() == "") { MessageBox.Show("ادخل " + fields[0].Item2); return; }
            var cols = string.Join(",", fields.Select(f => f.Item1));
            var marks = string.Join(",", fields.Select((f, i) => "$" + i));
            Db.Insert($"INSERT INTO {table}({cols}) VALUES({marks})",
                fields.Select(f => (object)boxes[f.Item1].Text).ToArray());
            Load();
        }))));
        Controls.Add(grid); Controls.Add(top);
        Load();
    }
}
