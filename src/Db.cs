using Microsoft.Data.Sqlite;
using System.Data;

public static class Db
{
    public static string DirPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlTajer");
    public static string DbPath = Path.Combine(DirPath, "altajer.db");
    static SqliteConnection conn;

    // overrideDir للاختبارات فقط: قاعدة مؤقتة مستقلة تماماً عن قاعدة البرنامج الحقيقية،
    // وبلا ترحيل أي قاعدة قديمة إليها.
    public static void Init(string overrideDir = null)
    {
        if (overrideDir != null) { DirPath = overrideDir; DbPath = Path.Combine(DirPath, "altajer.db"); }
        try { conn?.Close(); } catch { }
        Directory.CreateDirectory(DirPath);
        // ترحيل قاعدة النسخة التجريبية إن وجدت بجانب البرنامج ولم توجد قاعدة بيانات بعد
        var oldDb = Path.Combine(AppContext.BaseDirectory, "delphi.db");
        var prevDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Delphi", "delphi.db");
        if (overrideDir == null && !File.Exists(DbPath) && File.Exists(prevDir)) File.Copy(prevDir, DbPath);
        else if (overrideDir == null && !File.Exists(DbPath) && File.Exists(oldDb)) File.Copy(oldDb, DbPath);
        conn = new SqliteConnection($"Data Source={DbPath}");
        conn.Open();
        Exec("PRAGMA busy_timeout=5000"); // انتظار كاتب متزامن ثم إعادة الفحص داخل المعاملة
        Exec(Schema);
        Exec("INSERT OR IGNORE INTO users(name,password,role) VALUES('مدير','1234','مدير')");
        Exec("INSERT OR IGNORE INTO warehouses(name) VALUES('مخزن 1')");
        Exec("INSERT OR IGNORE INTO item_groups(name) VALUES('مواد غذائية')");
        Exec("INSERT INTO customers(name,type) SELECT 'عميل نقدي','قطاعي' WHERE NOT EXISTS(SELECT 1 FROM customers WHERE name='عميل نقدي')");
        Exec("INSERT OR IGNORE INTO settings(key,value) VALUES('cash_opening','0')");
        foreach (var col in new[] { "permissions TEXT DEFAULT ''", "active INTEGER DEFAULT 1" })
        { try { Exec($"ALTER TABLE users ADD COLUMN {col}"); } catch { } }
        Exec("UPDATE users SET role='المدير العام',permissions='*',active=1 WHERE name='مدير'");
        // أعمدة الضريبة (ترحيل آمن: الفواتير القديمة ضريبتها صفر)
        foreach (var col in new[] { "tax_amount REAL DEFAULT 0", "tax_pct_applied REAL DEFAULT 0" })
        { try { Exec($"ALTER TABLE invoices ADD COLUMN {col}"); } catch { } }
        // ربط مرتجع البيع بفاتورة وسطر البيع الأصليين (ترحيل آمن، المرتجعات القديمة بلا ربط)
        foreach (var col in new[] { "orig_invoice_id INTEGER", "orig_line_id INTEGER" })
        { try { Exec($"ALTER TABLE invoice_lines ADD COLUMN {col}"); } catch { } }
        foreach (var kv in new Dictionary<string,string>{
            ["company_name"]="منظومة التاجر للمبيعات والمخزون والحسابات",["currency"]="جنيه سوداني",
            ["tax_pct"]="0",["invoice_prefix"]="97",["thermal_printer"]="",["a4_printer"]="",
            ["company_phone"]="",["company_address"]=""})
            Exec("INSERT OR IGNORE INTO settings(key,value) VALUES($0,$1)", kv.Key, kv.Value);
        // ترحيل العملة: «د.ل» كانت الافتراضي القديم، فتُستبدل بالجنيه السوداني فقط إن لم
        // يخترها المستخدم صراحة (علامة currency_user_set تُكتب عند حفظ الإعدادات بقيمة مختلفة).
        // قواعد قديمة اختار صاحبها «د.ل» قبل وجود العلامة لا يمكن تمييزها من الافتراضي فتُرحَّل،
        // ويمكنه إعادة إدخالها وحفظها فتثبت بعدها.
        if (GetSetting("currency") == "د.ل" && GetSetting("currency_user_set") != "1")
            SetSetting("currency", "جنيه سوداني");
    }
    public static void Close()
    {
        try { conn?.Close(); } catch { }
        conn = null;
        SqliteConnection.ClearAllPools();
    }
    public static void Exec(string sql, params object[] args)
    {
        using var cmd = conn.CreateCommand(); cmd.CommandText = sql;
        for (int i = 0; i < args.Length; i++)
            cmd.Parameters.AddWithValue("$" + i, args[i] is decimal d ? (double)Money(d) : args[i] ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }
    public static long Insert(string sql, params object[] args)
    {
        Exec(sql, args);
        return ScalarLong("SELECT last_insert_rowid()");
    }
    public static double Scalar(string sql, params object[] args)
    {
        using var cmd = conn.CreateCommand(); cmd.CommandText = sql;
        for (int i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue("$" + i, args[i] ?? DBNull.Value);
        var v = cmd.ExecuteScalar();
        return v == null || v is DBNull ? 0 : Convert.ToDouble(v);
    }
    public static long ScalarLong(string sql, params object[] args) => (long)Scalar(sql, args);
    // ===== الأساس المحاسبي: decimal دقيق، تقريب 3 خانات (أجزاء الألف) =====
    // التخزين يبقى REAL حفاظاً على البيانات القديمة، لكن كل حساب في C# بـ decimal
    // ويُقرَّب لثلاث خانات عند الحفظ والقراءة، والجمع يتم في C# لا بـ SUM في SQL.
    public static decimal Money(decimal v) => Math.Round(v, 3, MidpointRounding.AwayFromZero);
    public static decimal Dec(object v) => v == null || v is DBNull ? 0m
        : Money(Convert.ToDecimal(v, System.Globalization.CultureInfo.InvariantCulture));
    public static decimal ScalarDec(string sql, params object[] args)
    {
        using var cmd = conn.CreateCommand(); cmd.CommandText = sql;
        for (int i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue("$" + i, args[i] ?? DBNull.Value);
        return Dec(cmd.ExecuteScalar());
    }
    // جمع decimal صفاً صفاً (لا SUM في SQL) لتجنب أخطاء floating point التراكمية
    public static decimal SumDec(string sql, params object[] args)
    {
        decimal total = 0m;
        foreach (DataRow r in Table(sql, args).Rows) total += Dec(r[0]);
        return Money(total);
    }
    public static decimal TaxPct()
    {
        var v = GetSetting("tax_pct");
        return decimal.TryParse(v, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var d) && d > 0 ? d : 0m;
    }
    // الدالة المركزية الوحيدة لحساب الفاتورة في كل الشاشات والتقارير:
    // الإجمالي = مجموع(الكمية×السعر − خصم السطر)؛ بعد الخصم = (الإجمالي − خصم ثابت)×(1 − خصم%/100)
    // الضريبة = بعد الخصم × نسبة الضريبة% (فقط إن كانت النسبة > 0 في الإعدادات)
    // الصافي = بعد الخصم + الضريبة؛ المتبقي = الصافي − المدفوع
    public record InvoiceCalc(decimal Total, decimal AfterDiscount, decimal TaxPctApplied,
        decimal TaxAmount, decimal Net, decimal Remaining);
    public static InvoiceCalc CalcInvoice(List<Line> lines, decimal discount, decimal discountPct,
        decimal paid, decimal? taxPct = null)
    {
        if (lines.Count == 0) throw new Exception("فاتورة بلا أصناف");
        if (discount < 0 || discountPct < 0 || discountPct > 100 || paid < 0)
            throw new Exception("قيم الخصم أو المدفوع غير صحيحة");
        decimal total = 0m;
        foreach (var l in lines)
        {
            if (l.Qty <= 0 || l.Pack <= 0 || l.Price < 0 || l.LineDiscount < 0
                || l.LineDiscount > Money(l.Qty * l.Price))
                throw new Exception("كمية أو سعر أو خصم سطر غير صحيح في سطر: " + l.Name);
            total += Money(l.Qty * l.Price) - l.LineDiscount;
        }
        total = Money(total);
        if (discount > total)
            throw new Exception($"الخصم الثابت ({discount:0.000}) أكبر من إجمالي الفاتورة ({total:0.000})");
        decimal after = Money((total - discount) * (1m - discountPct / 100m));
        decimal tp = taxPct ?? TaxPct();
        if (tp < 0 || tp > 100) throw new Exception("نسبة الضريبة غير صحيحة");
        decimal tax = Money(after * tp / 100m);
        decimal net = Money(after + tax);
        if (paid > net)
            throw new Exception($"المدفوع ({paid:0.000}) أكبر من صافي الفاتورة ({net:0.000})، لا تُقبل دفعة زائدة");
        return new InvoiceCalc(total, after, tp, tax, net, Money(net - paid));
    }
    static readonly string[] PayMethods = { "نقدي", "آجل", "بطاقة", "شيك", "تحويل" };
    public static long AddExpense(string type, decimal amount, string method, string date, string notes)
    {
        if (amount <= 0) throw new Exception("مبلغ المصروف يجب أن يكون أكبر من صفر");
        if (!PayMethods.Contains(method)) throw new Exception("طريقة دفع المصروف غير صحيحة");
        long id = Insert("INSERT INTO expenses(exp_type,amount,method,doc_date,notes) VALUES($0,$1,$2,$3,$4)",
            type, Money(amount), method, date, notes);
        Audit("مصروف " + method, type + " " + Money(amount).ToString("0.000"));
        return id;
    }
    public static long AddVoucher(string accountKind, long accountId, decimal amount, string method,
        string direction, string notes)
    {
        if (amount <= 0) throw new Exception("مبلغ السند يجب أن يكون أكبر من صفر");
        if (accountKind != "عميل" && accountKind != "مورد") throw new Exception("حساب السند غير صحيح");
        if (direction != "قبض" && direction != "صرف") throw new Exception("اتجاه السند غير صحيح");
        if (!PayMethods.Contains(method) || method == "آجل") throw new Exception("طريقة دفع السند غير صحيحة");
        string refNo = (direction == "قبض" ? "سند قبض " : "سند صرف ") + notes;
        long id = Insert(@"INSERT INTO payments(account_kind,account_id,amount,method,doc_date,ref,direction)
            VALUES($0,$1,$2,$3,$4,$5,$6)", accountKind, accountId, Money(amount), method,
            DateTime.Today.ToString("yyyy-MM-dd"), refNo, direction);
        Audit(refNo, accountKind + " " + Money(amount).ToString("0.000"));
        return id;
    }
    public static DataTable Table(string sql, params object[] args)
    {
        using var cmd = conn.CreateCommand(); cmd.CommandText = sql;
        for (int i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue("$" + i, args[i] ?? DBNull.Value);
        var dt = new DataTable();
        using var r = cmd.ExecuteReader();
        for (int i = 0; i < r.FieldCount; i++) dt.Columns.Add(r.GetName(i), typeof(object));
        while (r.Read())
        {
            var row = dt.NewRow();
            for (int i = 0; i < r.FieldCount; i++) row[i] = r.IsDBNull(i) ? DBNull.Value : r.GetValue(i);
            dt.Rows.Add(row);
        }
        return dt;
    }
    public static void AdjustStock(long item, decimal qty, string kind, string refNo)
    {
        Exec(@"INSERT INTO stock_balances(item_id,warehouse_id,qty) VALUES($0,1,$1)
               ON CONFLICT(item_id,warehouse_id) DO UPDATE SET qty=qty+excluded.qty", item, Money(qty));
        Exec("INSERT INTO stock_movements(item_id,warehouse_id,qty,kind,ref,doc_date) VALUES($0,1,$1,$2,$3,$4)",
            item, Money(qty), kind, refNo, DateTime.Today.ToString("yyyy-MM-dd"));
    }
    // رصيد العميل = افتتاحي + متبقي فواتير البيع − متبقي المرتجعات − سندات القبض
    // دفعات الفواتير لا تُحتسب ثانية: أثرها داخل «المتبقي» أصلاً، والسندات فقط (ref يبدأ بسند)
    public static decimal CustBalance(long id) => Money(
        ScalarDec("SELECT opening_balance FROM customers WHERE id=$0", id)
        + SumDec("SELECT remaining FROM invoices WHERE customer_id=$0 AND kind IN('بيع','نقطة بيع')", id)
        - SumDec("SELECT remaining FROM invoices WHERE customer_id=$0 AND kind='ترجيع'", id)
        - SumDec("SELECT amount FROM payments WHERE account_kind='عميل' AND account_id=$0 AND ref LIKE 'سند%' AND direction='قبض'", id)
        + SumDec("SELECT amount FROM payments WHERE account_kind='عميل' AND account_id=$0 AND ref LIKE 'سند%' AND direction='صرف'", id));
    // رصيد المورد = افتتاحي + متبقي فواتير الشراء − متبقي إرجاع الشراء − سندات الصرف
    public static decimal SupBalance(long id) => Money(
        ScalarDec("SELECT opening_balance FROM suppliers WHERE id=$0", id)
        + SumDec("SELECT remaining FROM invoices WHERE supplier_id=$0 AND kind='شراء'", id)
        - SumDec("SELECT remaining FROM invoices WHERE supplier_id=$0 AND kind='إرجاع شراء'", id)
        - SumDec("SELECT amount FROM payments WHERE account_kind='مورد' AND account_id=$0 AND ref LIKE 'سند%' AND direction='صرف'", id)
        + SumDec("SELECT amount FROM payments WHERE account_kind='مورد' AND account_id=$0 AND ref LIKE 'سند%' AND direction='قبض'", id));
    // كشف حساب تفصيلي: مجموع حركاته = الرصيد بالضبط
    public static List<(string date, string desc, decimal debit, decimal credit, decimal balance)>
        Statement(string accountKind, long id)
    {
        var rows = new List<(string, string, decimal, decimal, decimal)>();
        decimal bal = accountKind == "عميل"
            ? ScalarDec("SELECT opening_balance FROM customers WHERE id=$0", id)
            : ScalarDec("SELECT opening_balance FROM suppliers WHERE id=$0", id);
        rows.Add(("", "رصيد افتتاحي", bal > 0 ? bal : 0m, bal < 0 ? -bal : 0m, bal));
        string col = accountKind == "عميل" ? "customer_id" : "supplier_id";
        // الحركات مرتبة زمنياً مدمجة (فواتير وسندات معاً) حتى يصح الرصيد الجاري في كل سطر
        var moves = new List<(string date, long seq, string desc, decimal delta)>();
        foreach (DataRow r in Table($"SELECT id,doc_date,number,kind,remaining FROM invoices WHERE {col}=$0", id).Rows)
        {
            decimal rem = Dec(r["remaining"]); string kind = r["kind"].ToString();
            bool debit = kind is "بيع" or "نقطة بيع" or "شراء";
            moves.Add((r["doc_date"].ToString(), Convert.ToInt64(r["id"]),
                kind + " " + r["number"], debit ? rem : -rem));
        }
        foreach (DataRow r in Table(@"SELECT id,doc_date,ref,amount,direction FROM payments
            WHERE account_kind=$0 AND account_id=$1 AND ref LIKE 'سند%'", accountKind, id).Rows)
        {
            decimal amt = Dec(r["amount"]);
            bool reduces = (accountKind == "عميل") == (r["direction"].ToString() == "قبض");
            moves.Add((r["doc_date"].ToString(), Convert.ToInt64(r["id"]) + 1000000000L,
                r["ref"].ToString(), reduces ? -amt : amt));
        }
        foreach (var m in moves.OrderBy(m => m.date).ThenBy(m => m.seq))
        {
            bal = Money(bal + m.delta);
            rows.Add((m.date, m.desc, m.delta > 0 ? m.delta : 0m, m.delta < 0 ? -m.delta : 0m, bal));
        }
        return rows;
    }
    // الخزينة نقدية فقط: قبض نقدي − صرف نقدي − مصروفات نقدية (الآجل والبنكي خارجها)
    // بفترة: أول مدة = الافتتاحي + حركات ما قبل الفترة، والحركة داخل الفترة فقط
    public static (decimal opening, decimal receipts, decimal payments, decimal expCash, decimal movement, decimal closing)
        Cash(string from = null, string to = null)
    {
        decimal open = ScalarDec("SELECT CAST(value AS REAL) FROM settings WHERE key='cash_opening'");
        decimal Move(string f, string t, bool before)
        {
            string cond = before ? "doc_date<$0" : "doc_date BETWEEN $0 AND $1";
            object[] a = before ? new object[]{ f } : new object[]{ f, t };
            return SumDec($"SELECT amount FROM payments WHERE method='نقدي' AND direction='قبض' AND {cond}", a)
                 - SumDec($"SELECT amount FROM payments WHERE method='نقدي' AND direction='صرف' AND {cond}", a)
                 - SumDec($"SELECT amount FROM expenses WHERE method='نقدي' AND {cond}", a);
        }
        if (from == null)
        {
            decimal rec = SumDec("SELECT amount FROM payments WHERE method='نقدي' AND direction='قبض'");
            decimal pay = SumDec("SELECT amount FROM payments WHERE method='نقدي' AND direction='صرف'");
            decimal exp = SumDec("SELECT amount FROM expenses WHERE method='نقدي'");
            decimal move = Money(rec - pay - exp);
            return (open, rec, pay, exp, move, Money(open + move));
        }
        decimal periodOpen = Money(open + Move(from, null, true));
        decimal r2 = SumDec("SELECT amount FROM payments WHERE method='نقدي' AND direction='قبض' AND doc_date BETWEEN $0 AND $1", from, to);
        decimal p2 = SumDec("SELECT amount FROM payments WHERE method='نقدي' AND direction='صرف' AND doc_date BETWEEN $0 AND $1", from, to);
        decimal e2 = SumDec("SELECT amount FROM expenses WHERE method='نقدي' AND doc_date BETWEEN $0 AND $1", from, to);
        decimal m2 = Money(r2 - p2 - e2);
        return (periodOpen, r2, p2, e2, m2, Money(periodOpen + m2));
    }
    // صافي الحركات البنكية (بطاقة/شيك/تحويل) منفصلاً عن النقدية والآجل
    public static decimal BankNet(string from = null, string to = null)
    {
        string cond = from == null ? "" : " AND doc_date BETWEEN $0 AND $1";
        object[] a = from == null ? Array.Empty<object>() : new object[]{ from, to };
        return Money(
            SumDec($"SELECT amount FROM payments WHERE method IN('بطاقة','شيك','تحويل') AND direction='قبض'{cond}", a)
          - SumDec($"SELECT amount FROM payments WHERE method IN('بطاقة','شيك','تحويل') AND direction='صرف'{cond}", a)
          - SumDec($"SELECT amount FROM expenses WHERE method IN('بطاقة','شيك','تحويل'){cond}", a));
    }

    // الربح بلا ضريبة: إيراد البيع = الصافي − ضريبة المبيعات المحصلة (ليست إيراداً)،
    // والمرتجعات تُخصم بصافيها بعد إخراج ضريبتها بالمثل، فلا تدخل الضريبة في الربح أبداً.
    public static (decimal salesExTax, decimal returnsExTax, decimal taxSales, decimal taxReturns,
        decimal gross, decimal expenses, decimal net) Profit(string from, string to)
    {
        decimal Sum(string kinds, string col) => SumDec(
            $"SELECT {col} FROM invoices WHERE kind IN({kinds}) AND doc_date BETWEEN $0 AND $1", from, to);
        decimal salesNet = Sum("'بيع','نقطة بيع'", "net"), taxSales = Sum("'بيع','نقطة بيع'", "tax_amount");
        decimal retNet = Sum("'ترجيع'", "net"), taxReturns = Sum("'ترجيع'", "tax_amount");
        decimal salesCost = Sum("'بيع','نقطة بيع'", "cost_total"), retCost = Sum("'ترجيع'", "cost_total");
        decimal salesEx = Money(salesNet - taxSales), retEx = Money(retNet - taxReturns);
        decimal gross = Money((salesEx - retEx) - (salesCost - retCost));
        decimal exp = SumDec("SELECT amount FROM expenses WHERE doc_date BETWEEN $0 AND $1", from, to);
        return (salesEx, retEx, taxSales, taxReturns, gross, exp, Money(gross - exp));
    }

    public record Line(long ItemId, string Name, string Unit, decimal Pack, decimal Qty, decimal Price, decimal LineDiscount,
        long? OrigInvoiceId = null, long? OrigLineId = null);
    // الكمية الأساسية المرتجعة سابقاً من سطر بيع أصلي بعينه
    public static decimal ReturnedQty(long origLineId)
    {
        decimal t = 0m;
        foreach (DataRow r in Table("SELECT qty,pack_qty FROM invoice_lines WHERE orig_line_id=$0", origLineId).Rows)
            t += Dec(r["qty"]) * Dec(r["pack_qty"]);
        return Money(t);
    }
    // سطر بيع أصلي مرشح للإرجاع، ببياناته التاريخية والمتبقي القابل للإرجاع
    public record ReturnCandidate(long InvoiceId, long LineId, long? CustomerId, string Unit,
        decimal Qty, decimal Pack, decimal Price, decimal Cost, decimal SoldBase,
        decimal ReturnedBase, decimal RemainingBase);
    // كل أسطر الصنف في فاتورة البيع الأصلية التي فيها كمية متبقية تكفي المطلوب.
    // لا اختيار تلقائي عند التعدد: المتصل (الواجهة) يعرضها للمستخدم ليحدد السطر المقصود.
    public static List<ReturnCandidate> ReturnCandidates(string origNumber, long itemId, decimal baseQty)
    {
        var inv = Table("SELECT id,kind,customer_id FROM invoices WHERE number=$0", origNumber?.Trim() ?? "");
        if (inv.Rows.Count == 0) throw new Exception("فاتورة البيع الأصلية غير موجودة: " + origNumber);
        string k = inv.Rows[0]["kind"].ToString();
        if (k != "بيع" && k != "نقطة بيع") throw new Exception("الفاتورة الأصلية ليست فاتورة بيع");
        long invId = Convert.ToInt64(inv.Rows[0]["id"]);
        long? cust = inv.Rows[0]["customer_id"] is DBNull ? null : Convert.ToInt64(inv.Rows[0]["customer_id"]);
        var list = new List<ReturnCandidate>();
        foreach (DataRow r in Table("SELECT id,unit,qty,pack_qty,price,cost FROM invoice_lines WHERE invoice_id=$0 AND item_id=$1 ORDER BY id", invId, itemId).Rows)
        {
            long lid = Convert.ToInt64(r["id"]);
            decimal sold = Dec(r["qty"]) * Dec(r["pack_qty"]);
            decimal prev = ReturnedQty(lid);
            if (prev + baseQty <= sold)
                list.Add(new ReturnCandidate(invId, lid, cust, r["unit"]?.ToString() ?? "قطعة",
                    Dec(r["qty"]), Dec(r["pack_qty"]), Dec(r["price"]), Dec(r["cost"]),
                    sold, prev, Money(sold - prev)));
        }
        return list;
    }
    // إيجاد سطر قابل للإرجاع فقط إن كان وحيداً بلا غموض؛ تعدد الأسطر المؤهلة
    // (صنف مكرر بأسعار/تكاليف مختلفة) يُرفض حتى يُحدَّد السطر المقصود صراحة.
    public static (long invoiceId, long lineId) FindReturnableLine(string origNumber, long itemId, decimal baseQty)
    {
        var c = ReturnCandidates(origNumber, itemId, baseQty);
        if (c.Count == 0)
            throw new Exception("لا توجد كمية قابلة للإرجاع لهذا الصنف في الفاتورة الأصلية (بيعت أو أُرجعت بالكامل)");
        if (c.Count > 1)
            throw new Exception("الصنف مكرر في فاتورة البيع الأصلية في أكثر من سطر مؤهل للإرجاع؛ حدّد سطر البيع الأصلي المقصود صراحة حتى لا تُعتمد تكلفة تاريخية غير صحيحة");
        return (c[0].InvoiceId, c[0].LineId);
    }
    static readonly object InvoiceLock = new();
    public static (string number, decimal net, decimal remaining, decimal tax) CreateInvoice(
        string kind, long? custId, long? supId, List<Line> lines,
        decimal discount, decimal discountPct, decimal paid, string notes, string payMethod = "نقدي")
    {
      // قفل داخل العملية (اتصال واحد مشترك) + BEGIN IMMEDIATE ضد العمليات الأخرى:
      // فحص المخزون وكمية المرتجع المتبقية والترقيم والحفظ كلها داخل معاملة واحدة،
      // فلا يستطيع مرتجعان متزامنان تجاوز الكمية المباعة معاً.
      lock (InvoiceLock)
      {
        if (kind is not ("شراء" or "بيع" or "نقطة بيع" or "ترجيع" or "إرجاع شراء"))
            throw new Exception("نوع فاتورة غير صحيح: " + kind);
        if (!PayMethods.Contains(payMethod)) throw new Exception("طريقة الدفع غير صحيحة");
        if (payMethod == "آجل" && paid != 0)
            throw new Exception("الدفع الآجل يعني بلا مدفوع الآن؛ اجعل المدفوع صفراً أو اختر طريقة دفع أخرى");
        Exec("BEGIN IMMEDIATE");
        try {
        var calc = CalcInvoice(lines, discount, discountPct, paid);
        foreach (var l in lines)
            if (Scalar("SELECT COUNT(*) FROM items WHERE id=$0", l.ItemId) == 0)
                throw new Exception("صنف غير موجود في الفاتورة: " + l.Name);
        if (custId != null && Scalar("SELECT COUNT(*) FROM customers WHERE id=$0", custId.Value) == 0)
            throw new Exception("العميل المحدد غير موجود");
        if (supId != null && Scalar("SELECT COUNT(*) FROM suppliers WHERE id=$0", supId.Value) == 0)
            throw new Exception("المورد المحدد غير موجود");
        // تجميع الأسطر المكررة قبل فحص المخزون
        if (kind == "بيع" || kind == "نقطة بيع" || kind == "إرجاع شراء")
            foreach (var g in lines.GroupBy(l => l.ItemId))
            {
                decimal have = ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0 AND warehouse_id=1", g.Key);
                if (g.Sum(l => l.Qty * l.Pack) > have)
                    throw new Exception($"الكمية أكبر من المخزون: {g.First().Name} المتاح {have:0.###}");
            }
        // مرتجع البيع مرتبط إلزامياً بسطر البيع الأصلي: تكلفته التاريخية منه تحديداً،
        // ومجموع المرتجع سابقاً + الجديد (بوحدة أساسية) لا يتجاوز كمية السطر المباعة.
        var origCost = new Dictionary<long, decimal>();
        if (kind == "ترجيع")
        {
            foreach (var g in lines.GroupBy(l => l.OrigLineId))
            {
                if (g.Key == null)
                    throw new Exception("مرتجع البيع يجب ربطه بفاتورة البيع الأصلية وسطرها الأصلي");
                var o = Table(@"SELECT il.invoice_id,il.item_id,il.qty,il.pack_qty,il.cost,i.kind,i.customer_id
                    FROM invoice_lines il JOIN invoices i ON i.id=il.invoice_id WHERE il.id=$0", g.Key.Value);
                if (o.Rows.Count == 0) throw new Exception("سطر البيع الأصلي غير موجود");
                var orow = o.Rows[0];
                string okind = orow["kind"].ToString();
                if (okind != "بيع" && okind != "نقطة بيع")
                    throw new Exception("السطر المرتبط ليس سطر بيع أصلياً");
                if (g.Any(l => l.OrigInvoiceId != null && l.OrigInvoiceId.Value != Convert.ToInt64(orow["invoice_id"])))
                    throw new Exception("فاتورة البيع الأصلية لا تطابق سطر البيع الأصلي");
                if (g.Any(l => l.ItemId != Convert.ToInt64(orow["item_id"])))
                    throw new Exception("صنف المرتجع لا يطابق صنف سطر البيع الأصلي");
                // عميل المرتجع يطابق عميل فاتورة البيع الأصلية دائماً: الأصلية بلا عميل
                // مسجل مرجعها «عميل نقدي»، ويُرفض تمرير أي عميل مختلف عن المرجعي،
                // كما يُرفض جمع أسطر من أصول بعملاء مرجعيين مختلفين (بلا عميل + مسجل).
                long? origCust = orow["customer_id"] is DBNull ? null : Convert.ToInt64(orow["customer_id"]);
                long refCust = origCust ?? ScalarLong("SELECT id FROM customers WHERE name='عميل نقدي'");
                if (custId != null && custId.Value != refCust)
                    throw new Exception("عميل المرتجع لا يطابق عميل فاتورة البيع الأصلية");
                custId = refCust;
                decimal soldBase = Dec(orow["qty"]) * Dec(orow["pack_qty"]);
                decimal newBase = g.Sum(l => l.Qty * l.Pack);
                decimal prev = ReturnedQty(g.Key.Value);
                if (prev + newBase > soldBase)
                    throw new Exception($"كمية المرتجع تتجاوز المباع في السطر الأصلي: مباع {soldBase:0.###}، مرتجع سابقاً {prev:0.###}، جديد {newBase:0.###}");
                origCost[g.Key.Value] = Dec(orow["cost"]);
            }
        }
        // فاتورة أصلية بلا عميل مسجل (بيانات قديمة): يُربط المرتجع بـ«عميل نقدي» صراحة
        if (kind == "ترجيع" && custId == null)
            custId = ScalarLong("SELECT id FROM customers WHERE name='عميل نقدي'");
        decimal costTotal = 0m;
        if (kind == "بيع" || kind == "نقطة بيع")
            foreach (var l in lines)
                costTotal += Money(l.Qty * l.Pack * ScalarDec("SELECT cost FROM items WHERE id=$0", l.ItemId));
        string salesPrefix = new string((GetSetting("invoice_prefix") ?? "").Where(char.IsDigit).ToArray());
        if (salesPrefix.Length < 2) salesPrefix = "97";
        string prefix = kind switch { "شراء" => "91", "ترجيع" => "93", "إرجاع شراء" => "92", _ => salesPrefix };
        string number = prefix + (ScalarLong(
            "SELECT COALESCE(MAX(CAST(substr(number,$1) AS INTEGER)),0) FROM invoices WHERE number LIKE $0", prefix + "%", prefix.Length + 1) + 1).ToString("D7");
        string today = DateTime.Today.ToString("yyyy-MM-dd");
        long invId = Insert(@"INSERT INTO invoices(number,kind,doc_date,customer_id,supplier_id,warehouse_id,
            total,discount,discount_pct,net,paid,remaining,cost_total,notes,user_name,tax_amount,tax_pct_applied)
            VALUES($0,$1,$2,$3,$4,1,$5,$6,$7,$8,$9,$10,$11,$12,$13,$14,$15)",
            number, kind, today, custId, supId, calc.Total, discount, discountPct, calc.Net, paid,
            calc.Remaining, costTotal, notes, CurrentUser, calc.TaxAmount, calc.TaxPctApplied);
        foreach (var l in lines)
        {
            decimal cost = ScalarDec("SELECT cost FROM items WHERE id=$0", l.ItemId);
            if (kind == "ترجيع") cost = origCost[l.OrigLineId.Value]; // تاريخية من السطر الأصلي تحديداً
            Exec(@"INSERT INTO invoice_lines(invoice_id,item_id,unit,pack_qty,qty,price,line_discount,value,cost,orig_invoice_id,orig_line_id)
                   VALUES($0,$1,$2,$3,$4,$5,$6,$7,$8,$9,$10)",
                invId, l.ItemId, l.Unit, l.Pack, l.Qty, l.Price, l.LineDiscount,
                Money(l.Qty * l.Price) - l.LineDiscount, cost,
                kind == "ترجيع" ? (object)(l.OrigInvoiceId ?? ScalarLong("SELECT invoice_id FROM invoice_lines WHERE id=$0", l.OrigLineId.Value)) : null,
                kind == "ترجيع" ? (object)l.OrigLineId.Value : null);
            decimal baseQty = l.Qty * l.Pack;
            switch (kind)
            {
                case "شراء":
                    decimal oldQty = ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0 AND warehouse_id=1", l.ItemId);
                    decimal unitCost = l.Pack == 0 ? 0 : Money(l.Price / l.Pack);
                    decimal newCost = oldQty + baseQty > 0
                        ? Money((oldQty * cost + baseQty * unitCost) / (oldQty + baseQty)) : unitCost;
                    AdjustStock(l.ItemId, baseQty, "شراء", number);
                    Exec("UPDATE items SET cost=$0,last_purchase=$1 WHERE id=$2", newCost, unitCost, l.ItemId);
                    break;
                case "بيع": case "نقطة بيع":
                    AdjustStock(l.ItemId, -baseQty, "بيع", number);
                    Exec("UPDATE items SET last_sale=$0 WHERE id=$1", Money(l.Price / l.Pack), l.ItemId);
                    break;
                case "ترجيع":
                    AdjustStock(l.ItemId, baseQty, "مرتجع بيع", number);
                    costTotal += Money(baseQty * cost);
                    break;
                case "إرجاع شراء":
                    AdjustStock(l.ItemId, -baseQty, "مرتجع شراء", number);
                    break;
            }
        }
        if (kind == "ترجيع") Exec("UPDATE invoices SET cost_total=$0 WHERE id=$1", costTotal, invId);
        if (paid != 0)
        {
            string dir = kind is "بيع" or "نقطة بيع" or "إرجاع شراء" ? "قبض" : "صرف";
            string acct = custId != null ? "عميل" : supId != null ? "مورد" : "خزينة";
            Exec("INSERT INTO payments(account_kind,account_id,amount,method,doc_date,ref,direction) VALUES($0,$1,$2,$3,$4,$5,$6)",
                acct, custId ?? supId, paid, payMethod, today, number, dir);
        }
        Audit("فاتورة " + kind, number);
        Exec("COMMIT");
        return (number, calc.Net, calc.Remaining, calc.TaxAmount);
        } catch { try { Exec("ROLLBACK"); } catch { } throw; }
      }
    }

    // كلمات المرور مجزأة SHA-256 مع ملح باسم المستخدم؛ القديمة النصية تُرقّى عند أول دخول ناجح
    public static string HashPassword(string user, string pass)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        return "sha256:" + Convert.ToHexString(sha.ComputeHash(
            System.Text.Encoding.UTF8.GetBytes(user + "\u001f" + pass)));
    }
    // يعيد (الصلاحيات، مفعّل) أو null إن بيانات الدخول غير صحيحة
    public static (string perms, bool active)? Login(string user, string pass)
    {
        var dt = Table("SELECT password,permissions,active FROM users WHERE name=$0", user);
        if (dt.Rows.Count == 0) return null;
        string stored = dt.Rows[0]["password"]?.ToString() ?? "";
        bool ok = stored == HashPassword(user, pass) || stored == pass;
        if (!ok) return null;
        if (stored == pass) // ترقية كلمة مرور قديمة نصية فوراً
            Exec("UPDATE users SET password=$0 WHERE name=$1", HashPassword(user, pass), user);
        return (dt.Rows[0]["permissions"]?.ToString() ?? "",
            Convert.ToInt64(dt.Rows[0]["active"]) == 1);
    }
    public static string CurrentUser = "مدير";
    public static string CurrentPerms = "*";
    public static bool Can(string perm) =>
        CurrentPerms == "*" || CurrentPerms.Split(',').Contains(perm);
    public static void Audit(string action, string detail) =>
        Exec("INSERT INTO audit_log(user_name,action,detail) VALUES($0,$1,$2)", CurrentUser, action, detail);
    public static string GetSetting(string key) =>
        Table("SELECT value FROM settings WHERE key=$0", key) is { Rows.Count: > 0 } dt ? dt.Rows[0][0].ToString() : "";
    public static void SetSetting(string key, string value) =>
        Exec("INSERT INTO settings(key,value) VALUES($0,$1) ON CONFLICT(key) DO UPDATE SET value=excluded.value", key, value);
    public static void Backup(string path)
    {
        if (File.Exists(path)) File.Delete(path);
        Exec("VACUUM INTO $0", path);
        Audit("نسخ احتياطي", path);
    }
    public static void Restore(string path)
    {
        using (var test = new SqliteConnection($"Data Source={path};Mode=ReadOnly"))
        {
            test.Open();
            using var c = test.CreateCommand(); c.CommandText = "PRAGMA integrity_check";
            if (c.ExecuteScalar()?.ToString() != "ok")
                throw new Exception("الملف المختار ليس نسخة احتياطية سليمة");
            c.CommandText = @"SELECT COUNT(*) FROM sqlite_master WHERE type='table'
                AND name IN('users','items','customers','suppliers','invoices','invoice_lines','payments','settings')";
            if (Convert.ToInt64(c.ExecuteScalar()) < 8)
                throw new Exception("الملف المختار ليس نسخة احتياطية من منظومة التاجر");
        }
        conn.Close(); SqliteConnection.ClearAllPools();
        File.Copy(path, DbPath, true);
        Init(DirPath); // إعادة فتح + ترحيلات آمنة لأي مخطط أقدم
        Audit("استعادة نسخة احتياطية", path);
    }
    const string Schema = @"
CREATE TABLE IF NOT EXISTS users(id INTEGER PRIMARY KEY, name TEXT UNIQUE, password TEXT, role TEXT);
CREATE TABLE IF NOT EXISTS employees(id INTEGER PRIMARY KEY, name TEXT, phone TEXT, job TEXT, user_id INTEGER);
CREATE TABLE IF NOT EXISTS item_groups(id INTEGER PRIMARY KEY, name TEXT UNIQUE);
CREATE TABLE IF NOT EXISTS manufacturers(id INTEGER PRIMARY KEY, name TEXT UNIQUE);
CREATE TABLE IF NOT EXISTS warehouses(id INTEGER PRIMARY KEY, name TEXT UNIQUE);
CREATE TABLE IF NOT EXISTS items(id INTEGER PRIMARY KEY, code TEXT, name TEXT, alt_name TEXT,
 group_id INTEGER, manufacturer_id INTEGER, base_unit TEXT DEFAULT 'قطعة', barcode TEXT,
 cost REAL DEFAULT 0, last_purchase REAL DEFAULT 0, last_sale REAL DEFAULT 0,
 price_retail REAL DEFAULT 0, price_wholesale1 REAL DEFAULT 0, price_wholesale2 REAL DEFAULT 0,
 profit_pct REAL DEFAULT 0, min_qty REAL DEFAULT 0, return_value REAL DEFAULT 0,
 exchange_rate REAL DEFAULT 1, active INTEGER DEFAULT 1, image TEXT, expiry TEXT);
CREATE TABLE IF NOT EXISTS item_units(id INTEGER PRIMARY KEY, item_id INTEGER, unit TEXT,
 barcode TEXT UNIQUE, pack_qty REAL DEFAULT 1, sale_price REAL DEFAULT 0);
CREATE TABLE IF NOT EXISTS customers(id INTEGER PRIMARY KEY, name TEXT, type TEXT DEFAULT 'قطاعي',
 phone TEXT, email TEXT, address TEXT, region TEXT, governorate TEXT, classification TEXT,
 opening_balance REAL DEFAULT 0, credit_limit REAL DEFAULT 0, stopped INTEGER DEFAULT 0,
 stop_from TEXT, notes TEXT);
CREATE TABLE IF NOT EXISTS suppliers(id INTEGER PRIMARY KEY, name TEXT, phone TEXT, address TEXT,
 opening_balance REAL DEFAULT 0, notes TEXT);
CREATE TABLE IF NOT EXISTS assets(id INTEGER PRIMARY KEY, name TEXT, value REAL DEFAULT 0, notes TEXT);
CREATE TABLE IF NOT EXISTS bank_accounts(id INTEGER PRIMARY KEY, name TEXT, opening_balance REAL DEFAULT 0);
CREATE TABLE IF NOT EXISTS invoices(id INTEGER PRIMARY KEY, number TEXT UNIQUE, kind TEXT,
 doc_date TEXT, customer_id INTEGER, supplier_id INTEGER, warehouse_id INTEGER DEFAULT 1,
 total REAL DEFAULT 0, discount REAL DEFAULT 0, discount_pct REAL DEFAULT 0, net REAL DEFAULT 0,
 paid REAL DEFAULT 0, remaining REAL DEFAULT 0, cost_total REAL DEFAULT 0,
 status TEXT DEFAULT 'مرحّلة', notes TEXT, user_name TEXT);
CREATE TABLE IF NOT EXISTS invoice_lines(id INTEGER PRIMARY KEY, invoice_id INTEGER, item_id INTEGER,
 unit TEXT, pack_qty REAL DEFAULT 1, qty REAL, price REAL, line_discount REAL DEFAULT 0,
 value REAL, cost REAL DEFAULT 0, orig_invoice_id INTEGER, orig_line_id INTEGER);
CREATE TABLE IF NOT EXISTS stock_movements(id INTEGER PRIMARY KEY, item_id INTEGER, warehouse_id INTEGER,
 qty REAL, kind TEXT, ref TEXT, doc_date TEXT);
CREATE TABLE IF NOT EXISTS stock_balances(item_id INTEGER, warehouse_id INTEGER, qty REAL DEFAULT 0,
 PRIMARY KEY(item_id, warehouse_id));
CREATE TABLE IF NOT EXISTS payments(id INTEGER PRIMARY KEY, account_kind TEXT, account_id INTEGER,
 amount REAL, method TEXT DEFAULT 'نقدي', doc_date TEXT, ref TEXT, direction TEXT);
CREATE TABLE IF NOT EXISTS expenses(id INTEGER PRIMARY KEY, exp_type TEXT, amount REAL,
 method TEXT DEFAULT 'نقدي', doc_date TEXT, notes TEXT);
CREATE TABLE IF NOT EXISTS bank_movements(id INTEGER PRIMARY KEY, bank_id INTEGER, amount REAL,
 kind TEXT, doc_date TEXT, notes TEXT);
CREATE TABLE IF NOT EXISTS audit_log(id INTEGER PRIMARY KEY, user_name TEXT, action TEXT, detail TEXT, ts TEXT DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY, value TEXT);";
}
