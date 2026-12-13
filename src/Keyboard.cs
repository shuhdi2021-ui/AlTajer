/// اختصارات لوحة مفاتيح موحدة + Enter للتنقل والاعتماد في كل النماذج
static class Keyboard
{
    static readonly HashSet<Form> Done = new();
    public static void Start()
    {
        var timer = new System.Windows.Forms.Timer { Interval = 250 };
        timer.Tick += (s, e) =>
        {
            foreach (Form f in Application.OpenForms.Cast<Form>().ToList())
                Attach(f);
        };
        timer.Start();
    }
    static IEnumerable<Control> All(Control root)
    {
        foreach (Control c in root.Controls)
        {
            yield return c;
            foreach (var d in All(c)) yield return d;
        }
    }
    static void Attach(Form f)
    {
        if (Done.Contains(f)) return;
        Done.Add(f);
        f.KeyPreview = true;
        // Enter: اعتماد والانتقال للحقل التالي بالترتيب المنطقي (TabIndex/ترتيب الإضافة)
        foreach (var c in All(f))
        {
            if (c is TextBox or ComboBox or DateTimePicker or NumericUpDown)
            {
                c.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter)
                    {
                        e.Handled = true; e.SuppressKeyPress = true;
                        f.SelectNextControl((Control)s, true, true, true, true);
                    }
                };
            }
        }
        f.KeyDown += (s, e) => Handle(f, e);
    }
    static void ClickButton(Form f, string contains)
    {
        var b = All(f).OfType<Button>().FirstOrDefault(x => x.Text.Contains(contains) && x.Enabled);
        b?.PerformClick();
    }
    static void Handle(Form f, KeyEventArgs e)
    {
        string type = f.GetType().Name;
        bool handled = true;
        if (e.Control && e.KeyCode == Keys.S) ClickButton(f, "حفظ");
        else if (e.Control && e.KeyCode == Keys.P) ClickButton(f, "طباعة");
        else if (e.Control && e.KeyCode == Keys.F)
        {
            var tb = All(f).OfType<TextBox>().FirstOrDefault();
            tb?.Focus(); tb?.SelectAll();
        }
        else if (type == "MainForm")
        {
            switch (e.KeyCode)
            {
                case Keys.F1: new InvoiceForm("شراء").ShowDialog(); break;
                case Keys.F2: new InvoiceForm("بيع").ShowDialog(); break;
                case Keys.F3: new ReportForm().ShowDialog(); break;
                case Keys.F4: new CustomerForm().ShowDialog(); break;
                case Keys.F5: new PosForm("نقطة بيع").ShowDialog(); break;
                case Keys.F6: new PosForm("ترجيع").ShowDialog(); break;
                case Keys.F7: new ExpenseForm().ShowDialog(); break;
                case Keys.F8: new VoucherForm().ShowDialog(); break;
                case Keys.F9: new ReportForm().ShowDialog(); break;
                case Keys.F10: new SettingsForm().ShowDialog(); break;
                case Keys.F11: new UsersForm().ShowDialog(); break;
                case Keys.F12: new ItemForm().ShowDialog(); break;
                default: handled = false; break;
            }
        }
        else if (type == "PosForm")
        {
            switch (e.KeyCode)
            {
                case Keys.F1: case Keys.F5: ClickButton(f, "ترحيل"); break;
                case Keys.F8: ClickButton(f, "إضافة"); break;
                case Keys.F12: break; // حذف آخر سطر يعالجه نموذج نقطة البيع نفسه
                default: handled = false; break;
            }
        }
        else if (type == "InvoiceForm")
        {
            switch (e.KeyCode)
            {
                case Keys.F10: ClickButton(f, "حفظ"); break;
                case Keys.F12: ClickButton(f, "إضافة سطر"); break;
                case Keys.F1: ClickButton(f, "طباعة"); break;
                default: handled = false; break;
            }
        }
        else
        {
            switch (e.KeyCode)
            {
                case Keys.F10: ClickButton(f, "حفظ"); break;
                case Keys.F12: ClickButton(f, "إضافة"); break;
                case Keys.Escape: f.Close(); break;
                default: handled = false; break;
            }
        }
        if (handled) { e.Handled = true; e.SuppressKeyPress = true; }
    }
}
