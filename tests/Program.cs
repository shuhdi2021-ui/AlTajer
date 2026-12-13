// عزل كامل: قاعدة مؤقتة مستقلة لكل تشغيل، لا تمس قاعدة البرنامج الحقيقية أبداً،
// وتُنظَّف بعد الاختبار. إعادة التشغيل تُختبر داخل نفس التشغيل بمعرّفات متغيرات لا أرقام ثابتة.
string testDir = Path.Combine(Path.GetTempPath(), "altajer-tests-" + Guid.NewGuid().ToString("N"));
Db.Init(testDir);
Console.WriteLine("TEST DB (temporary, isolated): " + Db.DbPath);
int passed = 0, failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (ok) passed++; else { failed++; Environment.ExitCode = 1; } }
bool Throws(Action a) { try { a(); return false; } catch { return true; } }
// سطر بيع أصلي برقم فاتورته (لربط المرتجعات)
(long inv, long line) OrigOf(string number, long itemId) =>
    (Db.ScalarLong("SELECT id FROM invoices WHERE number=$0", number),
     Db.ScalarLong("SELECT il.id FROM invoice_lines il JOIN invoices i ON i.id=il.invoice_id WHERE i.number=$0 AND il.item_id=$1 ORDER BY il.id LIMIT 1", number, itemId));
Check("default currency is Sudanese pound", Db.GetSetting("currency") == "جنيه سوداني");
// ترحيل قاعدة قديمة: «د.ل» افتراضية بلا علامة اختيار -> جنيه سوداني
Db.SetSetting("currency", "د.ل"); Db.Exec("DELETE FROM settings WHERE key='currency_user_set'");
Db.Init(testDir);
Check("legacy default د.ل migrated to جنيه سوداني", Db.GetSetting("currency") == "جنيه سوداني");
// عملة اختارها المستخدم صراحة لا تُغيَّر
Db.SetSetting("currency", "د.ل"); Db.SetSetting("currency_user_set", "1");
Db.Init(testDir);
Check("user-chosen د.ل preserved", Db.GetSetting("currency") == "د.ل");
Db.SetSetting("currency", "جنيه سوداني");
// الرصيد الافتتاحي صفر افتراضياً في التركيب الجديد
Check("default cash opening is 0", Db.Cash().opening == 0m);
Db.SetSetting("cash_opening", "1000"); // قيمة فعلية يدخلها المستخدم لسيناريو الاختبار
long item = Db.Insert("INSERT INTO items(code,name,base_unit,barcode,cost,price_retail,price_wholesale1) VALUES('1','حليب','قطعة','111',0,5,4.5)");
Db.Exec("INSERT INTO item_units(item_id,unit,barcode,pack_qty,sale_price) VALUES($0,'قطعة','111',1,5)", item);
Db.Exec("INSERT INTO item_units(item_id,unit,barcode,pack_qty,sale_price) VALUES($0,'علبة','222',12,55)", item);
long cust = Db.Insert("INSERT INTO customers(name,type) VALUES('زبون','جملة 1')");
long sup = Db.Insert("INSERT INTO suppliers(name) VALUES('مورد')");
Check("customer balance before = 0", Db.CustBalance(cust) == 0m);
Check("supplier balance before = 0", Db.SupBalance(sup) == 0m);
Db.CreateInvoice("شراء", null, sup, new() { new(item, "حليب", "علبة", 12m, 10m, 48m, 0m) }, 0m, 0m, 480m, "");
Check("stock after buy1 120", Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item) == 120m);
Check("supplier balance after cash purchase = 0", Db.SupBalance(sup) == 0m);
Db.CreateInvoice("شراء", null, sup, new() { new(item, "حليب", "علبة", 12m, 10m, 60m, 0m) }, 0m, 0m, 0m, "");
Check("stock 240 + weighted cost 4.5", Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item) == 240m
    && Db.ScalarDec("SELECT cost FROM items WHERE id=$0", item) == 4.5m);
Check("supplier due 600", Db.SupBalance(sup) == 600m);
long cashId = Db.ScalarLong("SELECT id FROM customers WHERE name='عميل نقدي'");
var posSale1 = Db.CreateInvoice("نقطة بيع", cashId, null, new() { new(item, "حليب", "قطعة", 1m, 3m, 5m, 0m) }, 0m, 0m, 15m, "");
var custSale1 = Db.CreateInvoice("بيع", cust, null, new() { new(item, "حليب", "علبة", 12m, 1m, 54m, 0m) }, 0m, 0m, 20m, "");
Check("customer balance after partial sale = 34", Db.CustBalance(cust) == 34m);
Db.CreateInvoice("نقطة بيع", cashId, null, new() { new(item, "حليب", "علبة", 12m, 1m, 55m, 0m) }, 0m, 0m, 55m, "");
// مرتجع بيع نقدي: نقدية تخرج، رصيد العميل النقدي لا يتغير
decimal cashBeforeRet = Db.Cash().closing;
{ var o = OrigOf(posSale1.number, item); Db.CreateInvoice("ترجيع", cashId, null, new() { new(item, "حليب", "قطعة", 1m, 1m, 5m, 0m, o.inv, o.line) }, 0m, 0m, 5m, ""); }
Check("cash return reduces treasury by 5", Db.Cash().closing == cashBeforeRet - 5m);
Check("cash customer balance stays 0 after cash return", Db.CustBalance(cashId) == 0m);
// مرتجع بيع آجل: ينقّص رصيد العميل، لا يمس النقدية
decimal cashBeforeCreditRet = Db.Cash().closing;
{ var o = OrigOf(custSale1.number, item); Db.CreateInvoice("ترجيع", cust, null, new() { new(item, "حليب", "قطعة", 1m, 1m, 4.5m, 0m, o.inv, o.line) }, 0m, 0m, 0m, ""); }
Check("credit return reduces customer to 29.5", Db.CustBalance(cust) == 29.5m);
Check("credit return does not touch treasury", Db.Cash().closing == cashBeforeCreditRet);
Check("final stock 215", Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item) == 215m);
// مصروف نقدي وآجل وبنكي
Db.AddExpense("نقل", 20m, "نقدي", DateTime.Today.ToString("yyyy-MM-dd"), "");
decimal cashAfterCashExp = Db.Cash().closing;
Db.AddExpense("إيجار", 30m, "آجل", DateTime.Today.ToString("yyyy-MM-dd"), "");
Check("credit expense not in treasury", Db.Cash().closing == cashAfterCashExp);
Db.AddExpense("كهرباء", 7m, "بطاقة", DateTime.Today.ToString("yyyy-MM-dd"), "");
Check("bank expense not in treasury, bank net -7", Db.Cash().closing == cashAfterCashExp && Db.BankNet() == -7m);
var cash = Db.Cash();
Check("cash receipts 90 movement -415 closing 585", cash.receipts == 90m && cash.movement == -415m && cash.closing == 585m);
// خزينة الفترة
var period = Db.Cash(DateTime.Today.ToString("yyyy-MM-dd"), DateTime.Today.ToString("yyyy-MM-dd"));
Check("period treasury opening 1000 closing 585", period.opening == 1000m && period.closing == 585m);
var future = Db.Cash("2999-01-01", "2999-01-31");
Check("future period opening = closing 585, movement 0", future.opening == 585m && future.movement == 0m && future.closing == 585m);
// فاتورة خصم سطر ثابت + خصم نسبي
long item2 = Db.Insert("INSERT INTO items(code,name,base_unit,cost,price_retail) VALUES('2','سكر','قطعة',5,10)");
Db.Exec("INSERT INTO stock_balances(item_id,warehouse_id,qty) VALUES($0,1,50)", item2);
var r = Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 10m, 10m, 10m) }, 0m, 5m, 50m, "");
Check("discount net 85.5 remaining 35.5", r.net == 85.5m && r.remaining == 35.5m);
Check("customer balance 29.5+35.5=65", Db.CustBalance(cust) == 65m);
// خصم ثابت + نسبي معاً: (200-20)*0.9=162
var r2 = Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 20m, 10m, 0m) }, 20m, 10m, 162m, "");
Check("fixed+pct discount net 162 remaining 0", r2.net == 162m && r2.remaining == 0m);
// ممنوعات
Check("fixed discount > total blocked", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 1m, 10m, 0m) }, 11m, 0m, 0m, "")));
Check("paid > net blocked", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 1m, 10m, 0m) }, 0m, 0m, 10.001m, "")));
Check("oversell blocked", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 999m, 10m, 0m) }, 0m, 0m, 0m, "")));
Check("negative qty blocked", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, -1m, 10m, 0m) }, 0m, 0m, 0m, "")));
Check("discount pct >100 blocked", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 1m, 10m, 0m) }, 0m, 150m, 0m, "")));
Check("duplicate lines oversell blocked", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 15m, 10m, 0m), new(item2, "سكر", "قطعة", 1m, 15m, 10m, 0m) }, 0m, 0m, 0m, "")));
Check("empty invoice blocked", Throws(() => Db.CreateInvoice("بيع", cust, null, new(), 0m, 0m, 0m, "")));
Check("stock unchanged after blocked sales (20)", Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item2) == 20m);
// سند قبض وسند صرف ومبالغ ممنوعة
Db.AddVoucher("عميل", cust, 10m, "نقدي", "قبض", "دفعة");
Check("receipt voucher reduces customer 65->55", Db.CustBalance(cust) == 55m);
Db.AddVoucher("مورد", sup, 100m, "تحويل", "صرف", "دفعة");
Check("payment voucher reduces supplier 600->500", Db.SupBalance(sup) == 500m);
Check("bank voucher not in treasury", Db.Cash().receipts == 90m + 50m + 162m + 10m);
Check("zero voucher blocked", Throws(() => Db.AddVoucher("عميل", cust, 0m, "نقدي", "قبض", "")));
Check("negative voucher blocked", Throws(() => Db.AddVoucher("عميل", cust, -5m, "نقدي", "قبض", "")));
Check("zero expense blocked", Throws(() => Db.AddExpense("س", 0m, "نقدي", "2026-01-01", "")));
Check("negative expense blocked", Throws(() => Db.AddExpense("س", -1m, "نقدي", "2026-01-01", "")));
// مرتجع شراء آجل ينقّص المورد والمخزون
decimal stockBeforePR = Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item);
Db.CreateInvoice("إرجاع شراء", null, sup, new() { new(item, "حليب", "علبة", 12m, 1m, 60m, 0m) }, 0m, 0m, 0m, "");
Check("purchase return supplier 500->440, stock -12",
    Db.SupBalance(sup) == 440m && Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item) == stockBeforePR - 12m);
// كشف تفصيلي يطابق الرصيد
var stC = Db.Statement("عميل", cust);
Check("customer statement final = balance 55", stC[^1].balance == Db.CustBalance(cust) && Db.CustBalance(cust) == 55m);
var stS = Db.Statement("مورد", sup);
Check("supplier statement final = balance 440", stS[^1].balance == Db.SupBalance(sup) && Db.SupBalance(sup) == 440m);
// كسور عشرية متكررة بلا فروقات: 30 فاتورة × 0.1 + أسعار 0.333
long item3 = Db.Insert("INSERT INTO items(code,name,base_unit,cost,price_retail) VALUES('3','كسور','قطعة',0,0.1)");
Db.Exec("INSERT INTO stock_balances(item_id,warehouse_id,qty) VALUES($0,1,1000)", item3);
long cust2 = Db.Insert("INSERT INTO customers(name,type) VALUES('زبون كسور','قطاعي')");
for (int i = 0; i < 30; i++)
    Db.CreateInvoice("بيع", cust2, null, new() { new(item3, "كسور", "قطعة", 1m, 1m, 0.1m, 0m) }, 0m, 0m, 0m, "");
Check("30 x 0.1 = 3.000 exactly", Db.CustBalance(cust2) == 3.000m);
for (int i = 0; i < 3; i++)
    Db.CreateInvoice("بيع", cust2, null, new() { new(item3, "كسور", "قطعة", 1m, 3m, 0.333m, 0m) }, 0m, 0m, 0m, "");
Check("3 x (3 x 0.333=0.999) total 5.997 exactly", Db.CustBalance(cust2) == 5.997m);
var frac = Db.CalcInvoice(new() { new(item3, "كسور", "قطعة", 1m, 7m, 0.1m, 0m) }, 0m, 0m, 0.7m);
Check("7 x 0.1 = 0.700, paid in full remaining 0", frac.Net == 0.700m && frac.Remaining == 0m);
// ضريبة: صفر = لا ضريبة، 10% تظهر وتُحفظ
Check("tax 0 by default, no tax amount", Db.TaxPct() == 0m && r.tax == 0m);
Db.SetSetting("tax_pct", "10");
var rt = Db.CreateInvoice("بيع", cust2, null, new() { new(item3, "كسور", "قطعة", 1m, 10m, 10m, 0m) }, 0m, 0m, 110m, "");
Check("tax 10% on 100 = 10, net 110", rt.tax == 10m && rt.net == 110m && rt.remaining == 0m);
Check("tax stored on invoice", Db.ScalarDec("SELECT tax_amount FROM invoices WHERE number=$0", rt.number) == 10m
    && Db.ScalarDec("SELECT tax_pct_applied FROM invoices WHERE number=$0", rt.number) == 10m);
Db.SetSetting("tax_pct", "0");
// فشل عملية لا يترك حفظاً جزئياً: مشغّل يفشل عند إدخال الدفعة بعد الفاتورة والمخزون
Db.Exec(@"CREATE TRIGGER fail_pay BEFORE INSERT ON payments WHEN NEW.ref LIKE '97%'
          BEGIN SELECT RAISE(ABORT,'forced failure'); END");
decimal stockBeforeFail = Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item2);
long invCountBefore = Db.ScalarLong("SELECT COUNT(*) FROM invoices");
Check("forced mid-transaction failure throws", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 1m, 10m, 0m) }, 0m, 0m, 10m, "")));
Db.Exec("DROP TRIGGER fail_pay");
Check("rollback: no invoice, no stock change, no payment",
    Db.ScalarLong("SELECT COUNT(*) FROM invoices") == invCountBefore
    && Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item2) == stockBeforeFail);
// صلاحيات وإعدادات ونسخ احتياطي (سلوك قائم لم يتغير)
Db.CurrentPerms = "pos,print";
Check("cashier can pos not reports/settings", Db.Can("pos") && !Db.Can("reports") && !Db.Can("settings"));
Db.CurrentPerms = "*";
Db.SetSetting("currency", "جنيه سوداني"); Check("settings saved", Db.GetSetting("currency") == "جنيه سوداني");
string bk = Path.Combine(Path.GetTempPath(), "altajer-test-backup.db");
Db.Backup(bk); Check("backup file created", File.Exists(bk) && new FileInfo(bk).Length > 0);

// ===== ملاحظات المراجعة الست: طرق دفع الفواتير، ربح بلا ضريبة، تكلفة مرتجع تاريخية =====
string today = DateTime.Today.ToString("yyyy-MM-dd");
decimal bank0 = Db.BankNet(), cash0 = Db.Cash().closing;
var cardSale = Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 1m, 10m, 0m) }, 0m, 0m, 10m, "", "بطاقة");
Check("card sale: bank +10, treasury unchanged", Db.BankNet() == bank0 + 10m && Db.Cash().closing == cash0);
Check("card sale payment method stored", Db.Table("SELECT method FROM payments WHERE ref=$0", cardSale.number).Rows[0][0].ToString() == "بطاقة");
var chequeBuy = Db.CreateInvoice("شراء", null, sup, new() { new(item2, "سكر", "قطعة", 1m, 1m, 8m, 0m) }, 0m, 0m, 8m, "", "شيك");
Check("cheque purchase: bank -8, treasury unchanged", Db.BankNet() == bank0 + 2m && Db.Cash().closing == cash0);
var oCard = OrigOf(cardSale.number, item2);
var transferRet = Db.CreateInvoice("ترجيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 1m, 10m, 0m, oCard.inv, oCard.line) }, 0m, 0m, 10m, "", "تحويل");
Check("transfer return: bank -10, treasury unchanged", Db.BankNet() == bank0 - 8m && Db.Cash().closing == cash0);
Check("credit method with paid amount blocked", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 1m, 10m, 0m) }, 0m, 0m, 5m, "", "آجل")));
Check("invalid pay method blocked", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(item2, "سكر", "قطعة", 1m, 1m, 10m, 0m) }, 0m, 0m, 5m, "", "ذهب")));
// ربح بلا ضريبة: بيع 100 + ضريبة 10، تكلفة 50 -> ربح 50 لا 60؛ مرتجع مماثل يلغي الربح والضريبة
long item4 = Db.Insert("INSERT INTO items(code,name,base_unit,cost,price_retail) VALUES('4','ضريبة','قطعة',50,100)");
Db.Exec("INSERT INTO stock_balances(item_id,warehouse_id,qty) VALUES($0,1,10)", item4);
Db.SetSetting("tax_pct", "10");
var profit0 = Db.Profit(today, today);
var taxSale = Db.CreateInvoice("بيع", cust2, null, new() { new(item4, "ضريبة", "قطعة", 1m, 1m, 100m, 0m) }, 0m, 0m, 110m, "");
var profit1 = Db.Profit(today, today);
Check("profit excludes collected sales tax (gross +50 not +60)",
    profit1.gross - profit0.gross == 50m && profit1.taxSales - profit0.taxSales == 10m
    && profit1.salesExTax - profit0.salesExTax == 100m);
{ var o = OrigOf(taxSale.number, item4); Db.CreateInvoice("ترجيع", cust2, null, new() { new(item4, "ضريبة", "قطعة", 1m, 1m, 100m, 0m, o.inv, o.line) }, 0m, 0m, 110m, ""); }
var profit2 = Db.Profit(today, today);
Check("return tax handled compatibly (gross back, taxReturns +10)",
    profit2.gross == profit0.gross && profit2.taxReturns - profit0.taxReturns == 10m);
Db.SetSetting("tax_pct", "0");
// تكلفة مرتجع تاريخية: بيع بتكلفة 50 ثم تغيّرت التكلفة إلى 80، المرتجع يستعيد 50
var histSale = Db.CreateInvoice("بيع", cust2, null, new() { new(item4, "ضريبة", "قطعة", 1m, 1m, 100m, 0m) }, 0m, 0m, 100m, "");
Db.Exec("UPDATE items SET cost=80 WHERE id=$0", item4);
var oHist = OrigOf(histSale.number, item4);
var histRet = Db.CreateInvoice("ترجيع", cust2, null, new() { new(item4, "ضريبة", "قطعة", 1m, 1m, 100m, 0m, oHist.inv, oHist.line) }, 0m, 0m, 0m, "");
Check("sale return cost is historical 50 not current 80",
    Db.ScalarDec("SELECT cost_total FROM invoices WHERE number=$0", histRet.number) == 50m);
// ===== ربط مرتجع البيع بسطر البيع الأصلي: تكلفة تاريخية محددة ومنع تجاوز/تكرار =====
long item5 = Db.Insert("INSERT INTO items(code,name,base_unit,cost,price_retail) VALUES('5','مرتجع','قطعة',7,20)");
Db.Exec("INSERT INTO stock_balances(item_id,warehouse_id,qty) VALUES($0,1,100)", item5);
long custA = Db.Insert("INSERT INTO customers(name,type) VALUES('عميل أ','قطاعي')");
long custB = Db.Insert("INSERT INTO customers(name,type) VALUES('عميل ب','قطاعي')");
var saleA = Db.CreateInvoice("بيع", custA, null, new() { new(item5, "مرتجع", "قطعة", 1m, 10m, 20m, 0m) }, 0m, 0m, 200m, "");
Db.Exec("UPDATE items SET cost=9 WHERE id=$0", item5); // أحدث بيع لعميل آخر بتكلفة مختلفة
var saleB = Db.CreateInvoice("بيع", custB, null, new() { new(item5, "مرتجع", "قطعة", 1m, 10m, 20m, 0m) }, 0m, 0m, 200m, "");
Db.Exec("UPDATE items SET cost=13 WHERE id=$0", item5); // التكلفة الحالية مختلفة عن الاثنتين
var oA = OrigOf(saleA.number, item5); var oB = OrigOf(saleB.number, item5);
var partialRet = Db.CreateInvoice("ترجيع", custA, null, new() { new(item5, "مرتجع", "قطعة", 1m, 4m, 20m, 0m, oA.inv, oA.line) }, 0m, 0m, 80m, "");
Check("partial return cost from original line A (4x7=28, not latest 9 nor current 13)",
    Db.ScalarDec("SELECT cost_total FROM invoices WHERE number=$0", partialRet.number) == 28m);
Check("return line linked to original invoice+line in DB",
    Db.ScalarLong("SELECT orig_invoice_id FROM invoice_lines il JOIN invoices i ON i.id=il.invoice_id WHERE i.number=$0", partialRet.number) == oA.inv
    && Db.ScalarLong("SELECT orig_line_id FROM invoice_lines il JOIN invoices i ON i.id=il.invoice_id WHERE i.number=$0", partialRet.number) == oA.line);
decimal stock5 = Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item5);
Check("second return exceeding sold qty blocked (4+7>10)", Throws(() =>
    Db.CreateInvoice("ترجيع", custA, null, new() { new(item5, "مرتجع", "قطعة", 1m, 7m, 20m, 0m, oA.inv, oA.line) }, 0m, 0m, 0m, "")));
Check("stock unchanged after blocked excess return", Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item5) == stock5);
Db.CreateInvoice("ترجيع", custA, null, new() { new(item5, "مرتجع", "قطعة", 1m, 6m, 20m, 0m, oA.inv, oA.line) }, 0m, 0m, 120m, "");
Check("repeat return after full quantity returned blocked", Throws(() =>
    Db.CreateInvoice("ترجيع", custA, null, new() { new(item5, "مرتجع", "قطعة", 1m, 1m, 20m, 0m, oA.inv, oA.line) }, 0m, 0m, 0m, "")));
Check("return without original invoice/line blocked", Throws(() =>
    Db.CreateInvoice("ترجيع", custA, null, new() { new(item5, "مرتجع", "قطعة", 1m, 1m, 20m, 0m) }, 0m, 0m, 0m, "")));
Check("return linked to other customer's sale blocked", Throws(() =>
    Db.CreateInvoice("ترجيع", custA, null, new() { new(item5, "مرتجع", "قطعة", 1m, 1m, 20m, 0m, oB.inv, oB.line) }, 0m, 0m, 0m, "")));
Check("FindReturnableLine resolves by original invoice number",
    Db.FindReturnableLine(saleB.number, item5, 3m).lineId == oB.line);
// تحويل وحدات: بيع علبة (عبوة 12)، مرتجع 5 قطع ثم علبة كاملة يتجاوز، و7 قطع يكمل بالضبط
var salePack = Db.CreateInvoice("بيع", custB, null, new() { new(item5, "مرتجع", "علبة", 12m, 1m, 240m, 0m) }, 0m, 0m, 240m, "");
var oP = OrigOf(salePack.number, item5);
Db.CreateInvoice("ترجيع", custB, null, new() { new(item5, "مرتجع", "قطعة", 1m, 5m, 20m, 0m, oP.inv, oP.line) }, 0m, 0m, 100m, "");
Check("pack conversion: 5 pieces + full carton (12) exceeds sold 12, blocked", Throws(() =>
    Db.CreateInvoice("ترجيع", custB, null, new() { new(item5, "مرتجع", "علبة", 12m, 1m, 240m, 0m, oP.inv, oP.line) }, 0m, 0m, 0m, "")));
Db.CreateInvoice("ترجيع", custB, null, new() { new(item5, "مرتجع", "قطعة", 1m, 7m, 20m, 0m, oP.inv, oP.line) }, 0m, 0m, 140m, "");
Check("pack conversion: 5+7 pieces = sold carton exactly, further return blocked", Throws(() =>
    Db.CreateInvoice("ترجيع", custB, null, new() { new(item5, "مرتجع", "قطعة", 1m, 1m, 20m, 0m, oP.inv, oP.line) }, 0m, 0m, 0m, "")));

// ===== إصلاحات المراجعة الثلاث: عميل المرتجع، تزامن، تحديد سطر أصلي مكرر =====
// 1) مرتجع فاتورة باسم عميل بلا تمرير عميل: يرتبط بعميل الأصلية ورصيده يتأثر، لا عميل نقدي
long item6 = Db.Insert("INSERT INTO items(code,name,base_unit,cost,price_retail) VALUES('6','عميل مرتجع','قطعة',3,10)");
Db.Exec("INSERT INTO stock_balances(item_id,warehouse_id,qty) VALUES($0,1,100)", item6);
long custC = Db.Insert("INSERT INTO customers(name,type) VALUES('عميل ج','قطاعي')");
var saleC = Db.CreateInvoice("بيع", custC, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 10m, 10m, 0m) }, 0m, 0m, 40m, "");
Check("named sale customer balance 60 before return", Db.CustBalance(custC) == 60m);
var oC = OrigOf(saleC.number, item6);
decimal cashBalBefore = Db.CustBalance(cashId);
var retC = Db.CreateInvoice("ترجيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 2m, 10m, 0m, oC.inv, oC.line) }, 0m, 0m, 0m, "");
Check("return auto-linked to original invoice customer (not cash customer)",
    Db.ScalarLong("SELECT customer_id FROM invoices WHERE number=$0", retC.number) == custC);
Check("named customer balance reduced 60->40 by credit return", Db.CustBalance(custC) == 40m);
Check("cash customer balance untouched by named return", Db.CustBalance(cashId) == cashBalBefore);
// مرتجع فاتورة نقطة بيع بلا تمرير عميل: يرتبط بعميلها النقدي الأصلي
var posSaleC = Db.CreateInvoice("نقطة بيع", cashId, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 5m, 10m, 0m) }, 0m, 0m, 50m, "");
var oPosC = OrigOf(posSaleC.number, item6);
decimal treasuryBeforePosRet = Db.Cash().closing;
var retPosC = Db.CreateInvoice("ترجيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 1m, 10m, 0m, oPosC.inv, oPosC.line) }, 0m, 0m, 10m, "");
Check("POS return auto-linked to cash customer of original POS invoice",
    Db.ScalarLong("SELECT customer_id FROM invoices WHERE number=$0", retPosC.number) == cashId);
Check("POS cash return reduces treasury by 10, cash balance stays",
    Db.Cash().closing == treasuryBeforePosRet - 10m && Db.CustBalance(cashId) == cashBalBefore);
// 3) صنف مكرر في الفاتورة الأصلية بسعرين/تكلفتين: لا اختيار تلقائي، والتحديد الصريح يعتمد تكلفته
var dupSale = Db.CreateInvoice("بيع", custC, null, new() {
    new(item6, "عميل مرتجع", "قطعة", 1m, 5m, 10m, 0m),
    new(item6, "عميل مرتجع", "قطعة", 1m, 5m, 12m, 0m) }, 0m, 0m, 110m, "");
var dupLines = Db.Table("SELECT il.id FROM invoice_lines il JOIN invoices i ON i.id=il.invoice_id WHERE i.number=$0 ORDER BY il.id", dupSale.number);
long dupLine1 = Convert.ToInt64(dupLines.Rows[0][0]), dupLine2 = Convert.ToInt64(dupLines.Rows[1][0]);
Db.Exec("UPDATE invoice_lines SET cost=3 WHERE id=$0", dupLine1);
Db.Exec("UPDATE invoice_lines SET cost=4 WHERE id=$0", dupLine2);
var dupCands = Db.ReturnCandidates(dupSale.number, item6, 2m);
Check("duplicate item: two eligible original lines exposed for explicit choice",
    dupCands.Count == 2 && dupCands[0].Cost == 3m && dupCands[1].Cost == 4m && dupCands[1].Price == 12m);
Check("ambiguous original line auto-choice refused", Throws(() => Db.FindReturnableLine(dupSale.number, item6, 2m)));
long dupInv = Db.ScalarLong("SELECT id FROM invoices WHERE number=$0", dupSale.number);
var dupRet2 = Db.CreateInvoice("ترجيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 2m, 12m, 0m, dupInv, dupLine2) }, 0m, 0m, 24m, "");
Check("explicit second line return uses its historical cost (2x4=8)",
    Db.ScalarDec("SELECT cost_total FROM invoices WHERE number=$0", dupRet2.number) == 8m);
var dupRet1 = Db.CreateInvoice("ترجيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 2m, 10m, 0m, dupInv, dupLine1) }, 0m, 0m, 20m, "");
Check("explicit first line return uses its historical cost (2x3=6)",
    Db.ScalarDec("SELECT cost_total FROM invoices WHERE number=$0", dupRet1.number) == 6m);
// 2) تزامن فعلي: اتصال خارجي (عملية أخرى) يحتجز BEGIN IMMEDIATE ويدخل مرتجع 6 من مباع 10،
// ومرتجع متزامن 6 عبر Db ينتظر ثم يعيد الفحص داخل المعاملة فيُرفض، لا يتجاوز المجموع المباع
var concSale = Db.CreateInvoice("بيع", custC, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 10m, 10m, 0m) }, 0m, 0m, 100m, "");
var oConc = OrigOf(concSale.number, item6);
using (var ext = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Db.DbPath}"))
{
    ext.Open();
    void Ext(string sql) { using var c = ext.CreateCommand(); c.CommandText = sql; c.ExecuteNonQuery(); }
    Ext("BEGIN IMMEDIATE");
    Ext($"INSERT INTO invoices(number,kind,doc_date,customer_id,total,net,paid,remaining,cost_total) VALUES('939999999','ترجيع','{today}',{custC},60,60,60,0,18)");
    Ext($"INSERT INTO invoice_lines(invoice_id,item_id,unit,pack_qty,qty,price,value,cost,orig_invoice_id,orig_line_id) SELECT id,{item6},'قطعة',1,6,10,60,3,{oConc.inv},{oConc.line} FROM invoices WHERE number='939999999'");
    var concTask = Task.Run(() => Throws(() =>
        Db.CreateInvoice("ترجيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 6m, 10m, 0m, oConc.inv, oConc.line) }, 0m, 0m, 60m, "")));
    Thread.Sleep(400);
    Check("concurrent return waits for other writer (BEGIN IMMEDIATE)", !concTask.IsCompleted);
    Ext("COMMIT");
    Check("concurrent excess return rejected after re-check inside transaction", concTask.Result);
}
Check("total returned never exceeds sold under concurrency (6 of 10)", Db.ReturnedQty(oConc.line) == 6m);
// مرتجعان متزامنان داخل العملية: واحد فقط ينجح
var concSale2 = Db.CreateInvoice("بيع", custC, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 10m, 10m, 0m) }, 0m, 0m, 100m, "");
var oConc2 = OrigOf(concSale2.number, item6);
var t1 = Task.Run(() => Throws(() => Db.CreateInvoice("ترجيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 6m, 10m, 0m, oConc2.inv, oConc2.line) }, 0m, 0m, 60m, "")));
var t2 = Task.Run(() => Throws(() => Db.CreateInvoice("ترجيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 6m, 10m, 0m, oConc2.inv, oConc2.line) }, 0m, 0m, 60m, "")));
Task.WaitAll(t1, t2);
Check("two concurrent returns 6+6 of sold 10: exactly one succeeds, returned=6",
    t1.Result != t2.Result && Db.ReturnedQty(oConc2.line) == 6m);
// ===== نقطتا مراجعة 72f2285: عميل مرجعي للأصلية بلا عميل، وعدم تحديد تلقائي =====
// أصلية بلا عميل مسجل: مرجعها «عميل نقدي»؛ تمرير عميل مسجل مرفوض، وتمرير نقدي مقبول
var noCustSale = Db.CreateInvoice("بيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 10m, 10m, 0m) }, 0m, 0m, 100m, "");
var oNoCust = OrigOf(noCustSale.number, item6);
Check("original without customer + registered customer passed: rejected", Throws(() =>
    Db.CreateInvoice("ترجيع", custC, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 1m, 10m, 0m, oNoCust.inv, oNoCust.line) }, 0m, 0m, 10m, "")));
var retNoCust = Db.CreateInvoice("ترجيع", cashId, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 1m, 10m, 0m, oNoCust.inv, oNoCust.line) }, 0m, 0m, 10m, "");
Check("original without customer + cash customer passed: accepted and linked to cash",
    Db.ScalarLong("SELECT customer_id FROM invoices WHERE number=$0", retNoCust.number) == cashId);
var retNoCust2 = Db.CreateInvoice("ترجيع", null, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 1m, 10m, 0m, oNoCust.inv, oNoCust.line) }, 0m, 0m, 10m, "");
Check("original without customer + no customer passed: derived as cash customer",
    Db.ScalarLong("SELECT customer_id FROM invoices WHERE number=$0", retNoCust2.number) == cashId);
// جمع أسطر من أصل بلا عميل (مرجع نقدي) + أصل لعميل مسجل في مرتجع واحد: مرفوض بأي ترتيب
var regSale2 = Db.CreateInvoice("بيع", custC, null, new() { new(item6, "عميل مرتجع", "قطعة", 1m, 10m, 10m, 0m) }, 0m, 0m, 100m, "");
var oReg2 = OrigOf(regSale2.number, item6);
Check("mixed return lines: no-customer original + registered original rejected", Throws(() =>
    Db.CreateInvoice("ترجيع", null, null, new() {
        new(item6, "عميل مرتجع", "قطعة", 1m, 1m, 10m, 0m, oNoCust.inv, oNoCust.line),
        new(item6, "عميل مرتجع", "قطعة", 1m, 1m, 10m, 0m, oReg2.inv, oReg2.line) }, 0m, 0m, 20m, "")));
Check("mixed return lines reversed order also rejected", Throws(() =>
    Db.CreateInvoice("ترجيع", null, null, new() {
        new(item6, "عميل مرتجع", "قطعة", 1m, 1m, 10m, 0m, oReg2.inv, oReg2.line),
        new(item6, "عميل مرتجع", "قطعة", 1m, 1m, 10m, 0m, oNoCust.inv, oNoCust.line) }, 0m, 0m, 20m, "")));
Check("rejected mixed returns left quantities unchanged",
    Db.ReturnedQty(oNoCust.line) == 2m && Db.ReturnedQty(oReg2.line) == 0m);
// منطق قائمة اختيار السطر آلياً من المصدر: بلا تحديد تلقائي وزر معطل حتى الاختيار
// (التحقق البصري على ويندوز بلقطة المستخدم)
string formsPath = new[] {
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "src", "Forms.cs"),
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "native", "Forms.cs"),
    Path.Combine(Directory.GetCurrentDirectory(), "src", "Forms.cs"),
    Path.Combine(Directory.GetCurrentDirectory(), "..", "native", "Forms.cs") }
    .Select(Path.GetFullPath).First(File.Exists);
string formsSrc = File.ReadAllText(formsPath);
Check("line-choice dialog: no auto selection, approve disabled until user selects",
    formsSrc.Contains("list.SelectedIndex = -1")
    && formsSrc.Contains("Enabled = false")
    && formsSrc.Contains("ok.Enabled = list.SelectedIndex >= 0")
    && formsSrc.Contains("list.SelectedIndex < 0"));

// ===== مراجعة نهائية شاملة: حالات إضافية =====
Check("unknown invoice kind rejected", Throws(() =>
    Db.CreateInvoice("نوع خاطئ", cashId, null, new() { new(item, "حليب", "قطعة", 1m, 1m, 5m, 0m) }, 0m, 0m, 5m, "")));
Check("nonexistent item rejected", Throws(() =>
    Db.CreateInvoice("بيع", cust, null, new() { new(999999, "وهمي", "قطعة", 1m, 1m, 5m, 0m) }, 0m, 0m, 5m, "")));
Check("nonexistent customer rejected", Throws(() =>
    Db.CreateInvoice("بيع", 999999, null, new() { new(item, "حليب", "قطعة", 1m, 1m, 5m, 0m) }, 0m, 0m, 5m, "")));
Check("nonexistent supplier rejected", Throws(() =>
    Db.CreateInvoice("شراء", null, 999999, new() { new(item, "حليب", "قطعة", 1m, 1m, 5m, 0m) }, 0m, 0m, 5m, "")));
// بداية رقم الفاتورة من الإعدادات تُستخدم لمبيعات جديدة
Db.SetSetting("invoice_prefix", "55");
var prefixed = Db.CreateInvoice("نقطة بيع", cashId, null, new() { new(item, "حليب", "قطعة", 1m, 1m, 5m, 0m) }, 0m, 0m, 5m, "");
Check("invoice_prefix setting applied to sales numbering", prefixed.number.StartsWith("55"));
Db.SetSetting("invoice_prefix", "97");
// كشف الحساب مرتب زمنياً: سند بتاريخ أقدم يظهر قبل فاتورة أحدث في الرصيد الجاري
long custStmt = Db.Insert("INSERT INTO customers(name,type,opening_balance) VALUES('كشف زمني','قطاعي',0)");
Db.Exec("INSERT INTO payments(account_kind,account_id,amount,method,doc_date,ref,direction) VALUES('عميل',$0,10,'نقدي','2026-01-01','سند قبض قديم','قبض')", custStmt);
Db.Exec("INSERT INTO invoices(number,kind,doc_date,customer_id,total,net,paid,remaining) VALUES('970009999','بيع','2026-06-01',$0,30,30,0,30)", custStmt);
var stmt = Db.Statement("عميل", custStmt);
Check("statement chronological: old voucher before newer invoice, final = balance",
    stmt.Count == 3 && stmt[1].desc.Contains("سند") && stmt[1].balance == -10m
    && stmt[2].balance == 20m && Db.CustBalance(custStmt) == 20m);
// كلمات المرور: دخول قديم نصي يُرقّى لمجزأة، وخاطئ مرفوض، ومعطّل معروف
Db.Exec("INSERT INTO users(name,password,role,permissions,active) VALUES('كاشير اختبار','secret','الكاشير','pos,returns,print',1)");
var login1 = Db.Login("كاشير اختبار", "secret");
string storedPw = Db.Table("SELECT password FROM users WHERE name='كاشير اختبار'").Rows[0][0].ToString();
Check("legacy plaintext password login works and upgrades to hash",
    login1 is { active: true } && storedPw.StartsWith("sha256:") && !storedPw.Contains("secret"));
Check("hashed password login still works, wrong rejected",
    Db.Login("كاشير اختبار", "secret") != null && Db.Login("كاشير اختبار", "wrong") == null);
Db.Exec("UPDATE users SET active=0 WHERE name='كاشير اختبار'");
Check("disabled user login flagged inactive", Db.Login("كاشير اختبار", "secret") is { active: false });
// النسخ الاحتياطي والاستعادة: ملف SQLite غريب مرفوض، ونسخة سليمة تُستعاد
string bkPath = Path.Combine(testDir, "backup-test.db");
Db.Backup(bkPath);
Check("backup file created", File.Exists(bkPath) && new FileInfo(bkPath).Length > 0);
string foreignPath = Path.Combine(testDir, "foreign.db");
using (var fc = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={foreignPath}"))
{ fc.Open(); using var cmd = fc.CreateCommand(); cmd.CommandText = "CREATE TABLE x(a)"; cmd.ExecuteNonQuery(); }
Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
Check("restore rejects foreign sqlite file", Throws(() => Db.Restore(foreignPath)));
decimal stockBeforeRestore = Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item);
Db.Restore(bkPath);
Check("restore valid backup preserves data",
    Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item) == stockBeforeRestore);
// صلاحيات: فحص المصدر أن كل مداخل الشاشة الرئيسية والاختصارات محروسة
string progSrc = File.ReadAllText(Path.Combine(Path.GetDirectoryName(formsPath), "Program.cs"));
string kbSrc = File.ReadAllText(Path.Combine(Path.GetDirectoryName(formsPath), "Keyboard.cs"));
Check("main entries and shortcuts permission-guarded in source",
    progSrc.Contains("Guard(\"pos\"") && progSrc.Contains("Guard(\"returns\"")
    && progSrc.Contains("Guard(\"purchase\"") && kbSrc.Contains("Guard(\"settings\")")
    && kbSrc.Contains("Guard(\"users\")") && kbSrc.Contains("Guard(\"vouchers\")"));
Check("purchase-return UI entry exists (supplier invoice form)",
    progSrc.Contains("إرجاع شراء") && formsSrc.Contains("kind is \"شراء\" or \"إرجاع شراء\""));
Check("print pagination and configured printer in source",
    progSrc.Contains("e.HasMorePages") && progSrc.Contains("thermal_printer"));
// إعادة تشغيل على نفس القاعدة المؤقتة بمعرّفات متغيرة
decimal stockItemBefore = Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item);
decimal custBalBefore = Db.CustBalance(cust);
Db.Close(); Db.Init(testDir);
Check("restart persistence (stock + customer balance, variable ids)",
    Db.ScalarDec("SELECT qty FROM stock_balances WHERE item_id=$0", item) == stockItemBefore
    && Db.CustBalance(cust) == custBalBefore);
Db.Close();
try { Directory.Delete(testDir, true); } catch { }
Check("temporary test database cleaned up", !Directory.Exists(testDir));
Console.WriteLine($"RESULT {passed} passed, {failed} failed");
Console.WriteLine("ALL DONE");
