using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TracExplorer.Common;

namespace TracExplorer.CommonTest
{
    [TestClass]
    public class ServerCredentialTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private static void AssertMissing(string server)
        {
            try
            {
                var ignored = new ServerDetails(server) { RequiredAuthentication = AuthenticationTypes.BasicAuthentication }.Password;
                Assert.Fail("Expected the credential to be absent.");
            }
            catch (InvalidOperationException) { }
        }

        [TestMethod]
        public void LegacyCredentialsMigrateAndFollowServerChanges()
        {
            var pathField = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid().ToString("N"));
            string config = Path.Combine(directory, "servers.xml");
            string suffix = Guid.NewGuid().ToString("N");
            string first = "https://example.invalid/" + suffix + "/";
            string second = first + "renamed/";
            Directory.CreateDirectory(directory);
            object oldPath = pathField.GetValue(null);
            try
            {
                pathField.SetValue(null, config);
                var root = new CommonRoot();
                root.Servers.Add(new ServerDetails(first, "user", "legacy-password"));
                using (var file = File.Create(config)) new XmlSerializer(typeof(CommonRoot)).Serialize(file, root);

                var migrated = CommonRoot.ReadLatest();
                Assert.AreEqual("legacy-password", migrated.Servers[0].Password);
                Assert.IsNull(migrated.Servers[0].EncryptPassword);
                Assert.IsFalse(File.ReadAllText(config).Contains("<EncryptPassword>"));

                var edited = new ServerDetails(second, "user", "changed-password");
                CommonRoot.SaveServer(first, edited);
                Assert.AreEqual("changed-password", CommonRoot.ReadLatest().Servers[0].Password);
                AssertMissing(first);

                CommonRoot.SaveServer(second, new ServerDetails(second));
                AssertMissing(second);
                CommonRoot.DeleteServer(second);
            }
            finally
            {
                var store = typeof(CommonRoot).Assembly.GetType("TracExplorer.Common.CredentialStore");
                var delete = store.GetMethod("Delete", BindingFlags.Static | BindingFlags.NonPublic);
                try { delete.Invoke(null, new object[] { first }); }
                finally
                {
                    try { delete.Invoke(null, new object[] { second }); }
                    finally { pathField.SetValue(null, oldPath); Directory.Delete(directory, true); }
                }
            }
        }

        private static void AssertServerLayout(AddNewServerForm form)
        {
            var type = typeof(AddNewServerForm);
            var wizard = (Gui.Wizard.Wizard)type.GetField("wizard1", PrivateInstance).GetValue(form);
            foreach (var pair in new[] { new[] { "label1", "txtServer" }, new[] { "label2", "txtUsername" }, new[] { "label3", "txtPassword" } })
            {
                var label = (Control)type.GetField(pair[0], PrivateInstance).GetValue(form);
                var input = (Control)type.GetField(pair[1], PrivateInstance).GetValue(form);
                Assert.IsTrue(label.Bottom < input.Top, pair[0] + " overlaps its input");
                Assert.AreEqual(SystemFonts.MessageBoxFont.FontFamily.Name, input.Font.FontFamily.Name);
            }
            var buttons = wizard.Controls.Find("pnlButtons", false)[0];
            foreach (Control button in buttons.Controls)
            {
                if (!(button is Button)) continue;
                Assert.IsTrue(button.Height >= button.Font.Height + 8);
                Assert.IsTrue(button.Bottom <= buttons.ClientSize.Height);
            }
        }

        [TestMethod]
        public void ServerFormValidatesEachAuthenticationMode()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new AddNewServerForm())
                    {
                        form.Show();
                        Application.DoEvents();
                        var wizard = (Gui.Wizard.Wizard)typeof(AddNewServerForm).GetField("wizard1", PrivateInstance).GetValue(form);
                        AssertServerLayout(form);
                        var url = (TextBox)typeof(AddNewServerForm).GetField("txtServer", PrivateInstance).GetValue(form);
                        var user = (TextBox)typeof(AddNewServerForm).GetField("txtUsername", PrivateInstance).GetValue(form);
                        var password = (TextBox)typeof(AddNewServerForm).GetField("txtPassword", PrivateInstance).GetValue(form);
                        var basic = (RadioButton)typeof(AddNewServerForm).GetField("rdoAuth_Basic", PrivateInstance).GetValue(form);
                        var cert = (RadioButton)typeof(AddNewServerForm).GetField("rdoAuth_ClientCert", PrivateInstance).GetValue(form);
                        var none = (RadioButton)typeof(AddNewServerForm).GetField("rdoAuth_None", PrivateInstance).GetValue(form);
                        Assert.IsFalse(wizard.NextEnabled);
                        url.Text = "https://example.invalid/";
                        Assert.IsTrue(wizard.NextEnabled);
                        Assert.AreEqual(AuthenticationTypes.None, form.SelectedAuthType());
                        basic.Checked = true;
                        Assert.IsFalse(wizard.NextEnabled);
                        user.Text = "user";
                        Assert.IsFalse(wizard.NextEnabled);
                        password.Text = "password";
                        Assert.IsTrue(wizard.NextEnabled);
                        cert.Checked = true;
                        Assert.IsTrue(wizard.NextEnabled);
                        user.Text = "";
                        Assert.IsFalse(wizard.NextEnabled);
                        none.Checked = true;
                        Assert.IsTrue(wizard.NextEnabled);
                        url.Text = "https://user:secret@example.invalid/";
                        Assert.IsFalse(wizard.NextEnabled);
                        form.Close();
                    }
                    using (var form = new AddNewServerForm(new ServerDetails("https://example.invalid/", "existing", "saved")))
                    {
                        form.Show();
                        Application.DoEvents();
                        var wizard = (Gui.Wizard.Wizard)typeof(AddNewServerForm).GetField("wizard1", PrivateInstance).GetValue(form);
                        Assert.IsTrue(wizard.NextEnabled, "An unchanged saved Basic credential should be valid.");
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }
    }
}