using System.Globalization;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TracExplorer.Common;

namespace TracExplorer.CommonTest
{
    [TestClass]
    public class LocalizationTests
    {
        [TestMethod]
        public void TortoiseProviderUsesConfiguredLanguageAndRestoresCallerCulture()
        {
            int language;
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\TortoiseSVN"))
            {
                object value = key == null ? null : key.GetValue("LanguageID");
                language = value is int ? (int)value : 1033;
            }
            CultureInfo configured;
            try { configured = CultureInfo.GetCultureInfo(language); }
            catch (CultureNotFoundException) { return; }
            var previous = Thread.CurrentThread.CurrentUICulture;
            try
            {
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
                var provider = new TracExplorer.TSVNTrac.TracProvider();
                string text = provider.GetLinkText(System.IntPtr.Zero, "");
                Assert.AreEqual(configured.TwoLetterISOLanguageName == "ja" ? "チケットを選択" : "Choose tickets", text);
                Assert.AreEqual("fr-FR", Thread.CurrentThread.CurrentUICulture.Name);
            }
            finally { Thread.CurrentThread.CurrentUICulture = previous; }
        }

        [TestMethod]
        public void JapaneseUiResourcesCoverEnglishKeysAndFormatArguments()
        {
            var manager = new System.Resources.ResourceManager("TracExplorer.Common.Properties.Resources", typeof(CommonResources).Assembly);
            var english = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false);
            var japanese = manager.GetResourceSet(CultureInfo.GetCultureInfo("ja"), true, false);
            Assert.IsNotNull(english);
            Assert.IsNotNull(japanese);
            foreach (System.Collections.DictionaryEntry entry in english)
            {
                if (!(entry.Value is string)) continue;
                string key = (string)entry.Key;
                string translated = japanese.GetString(key);
                Assert.IsNotNull(translated, "Missing Japanese resource: " + key);
                var expected = System.Text.RegularExpressions.Regex.Matches((string)entry.Value, @"\{\d+[^}]*\}");
                var actual = System.Text.RegularExpressions.Regex.Matches(translated, @"\{\d+[^}]*\}");
                var expectedItems = new System.Collections.Generic.List<string>();
                var actualItems = new System.Collections.Generic.List<string>();
                foreach (System.Text.RegularExpressions.Match match in expected) expectedItems.Add(match.Value);
                foreach (System.Text.RegularExpressions.Match match in actual) actualItems.Add(match.Value);
                expectedItems.Sort(System.StringComparer.Ordinal);
                actualItems.Sort(System.StringComparer.Ordinal);
                CollectionAssert.AreEqual(expectedItems, actualItems, "Format arguments differ: " + key);
            }
        }

        [TestMethod]
        public void DefaultQueriesUseUiLanguageAndKeepExistingEditSelections()
        {
            System.Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    foreach (var culture in new[] { "en-US", "ja-JP" })
                    {
                        Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                        using (var form = new AddNewServerForm())
                        {
                            form.Result.RequiredAuthentication = AuthenticationTypes.IntegratedAuthentication;
                            form.Result.Username = "tester";
                            var type = typeof(AddNewServerForm);
                            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                            type.GetMethod("wizardPage3_ShowFromNext", flags).Invoke(form, new object[] { null, System.EventArgs.Empty });
                            var list = (System.Windows.Forms.CheckedListBox)type.GetField("lstTicketQueries", flags).GetValue(form);
                            string[] expectedNames = culture == "ja-JP"
                                ? new[] { "対応中のチケット", "対応中のタスク", "すべてのチケット", "新規チケット", "自分が担当する対応中のチケット", "自分が担当する対応中のタスク", "自分が報告したチケット" }
                                : new[] { "Active Tickets", "Active Tasks", "All Tickets", "New Tickets", "My Active Tickets", "My Active Tasks", "Tickets Reported By Me" };
                            string[] expectedFilters = { "status!=closed", "type=task&status!=closed", "status!=non_existant_status", "status=new", "status!=closed&owner=tester", "type=task&status!=closed&owner=tester", "reporter=tester" };
                            Assert.AreEqual(expectedNames.Length, list.Items.Count);
                            for (int i = 0; i < expectedNames.Length; i++)
                            {
                                var query = (TicketQueryDefinition)list.Items[i];
                                Assert.AreEqual(expectedNames[i], query.Name);
                                Assert.AreEqual(expectedFilters[i], query.Filter);
                                Assert.IsFalse(list.GetItemChecked(i));
                            }
                        }
                        var existing = new ServerDetails { Server = "https://example.invalid/" };
                        existing.TicketQueries.Add(new TicketQueryDefinition("Existing query", "status=new"));
                        using (var form = new AddNewServerForm(existing))
                        {
                            var type = typeof(AddNewServerForm);
                            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                            type.GetMethod("wizardPage3_ShowFromNext", flags).Invoke(form, new object[] { null, System.EventArgs.Empty });
                            var list = (System.Windows.Forms.CheckedListBox)type.GetField("lstTicketQueries", flags).GetValue(form);
                            Assert.IsFalse(list.Enabled);
                            Assert.AreEqual("Existing query", ((TicketQueryDefinition)list.Items[0]).Name);
                            Assert.IsTrue(list.GetItemChecked(0));
                            for (int i = 1; i < list.Items.Count; i++) Assert.IsFalse(list.GetItemChecked(i));
                        }
                    }
                }
                catch (System.Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void MissingIconMessageUsesUiLanguage()
        {
            var previous = Thread.CurrentThread.CurrentUICulture;
            try
            {
                foreach (var culture in new[] { "en-US", "ja-JP" })
                {
                    Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                    try { LucideIcons.Get("missing-test-icon", 96); Assert.Fail("Expected missing icon failure."); }
                    catch (System.InvalidOperationException ex)
                    {
                        StringAssert.Contains(ex.Message, culture == "ja-JP" ? "アイコンが見つかりません" : "Missing icon");
                        StringAssert.Contains(ex.Message, "missing-test-icon.png");
                    }
                }
            }
            finally { Thread.CurrentThread.CurrentUICulture = previous; }
        }

        [TestMethod]
        public void UiResourcesFollowUiCultureAndFallBackToEnglish()
        {
            var previous = Thread.CurrentThread.CurrentUICulture;
            try
            {
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
                Assert.AreEqual("Search:", CommonResources.GetString("Label_Search"));
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("ja-JP");
                Assert.AreEqual("検索:", CommonResources.GetString("Label_Search"));
                Assert.AreEqual("チケット: 2/3", string.Format(CommonResources.GetString("Status_TicketCount"), 2, 3));
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
                Assert.AreEqual("Search:", CommonResources.GetString("Label_Search"));
            }
            finally { Thread.CurrentThread.CurrentUICulture = previous; }
        }
    }
}
