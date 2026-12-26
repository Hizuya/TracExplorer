namespace TracExplorer.Common
{
    partial class AddNewServerForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {

            this.wizard1 = new Gui.Wizard.Wizard();
            this.wizardPage1 = new Gui.Wizard.WizardPage();
            this.rdoAuth_ClientCert = new System.Windows.Forms.RadioButton();
            this.rdoAuth_Basic = new System.Windows.Forms.RadioButton();
            this.rdoAuth_Integrated = new System.Windows.Forms.RadioButton();
            this.rdoAuth_None = new System.Windows.Forms.RadioButton();
            this.grpBoxAuth = new System.Windows.Forms.GroupBox();
            this.txtPassword = new System.Windows.Forms.TextBox();
            this.label3 = new System.Windows.Forms.Label();
            this.txtUsername = new System.Windows.Forms.TextBox();
            this.label2 = new System.Windows.Forms.Label();
            this.txtServer = new System.Windows.Forms.TextBox();
            this.label1 = new System.Windows.Forms.Label();
            this.wizardPage3 = new Gui.Wizard.WizardPage();
            this.chkSelectAll = new System.Windows.Forms.CheckBox();
            this.lstTicketQueries = new System.Windows.Forms.CheckedListBox();
            this.label4 = new System.Windows.Forms.Label();
            this.wizardPage2 = new Gui.Wizard.WizardPage();
            this.pictureBox1 = new System.Windows.Forms.PictureBox();
            this.lblError = new System.Windows.Forms.Label();
            this.lblStatus = new System.Windows.Forms.Label();
            this.wizard1.SuspendLayout();
            this.wizardPage1.SuspendLayout();
            this.grpBoxAuth.SuspendLayout();
            this.wizardPage3.SuspendLayout();
            this.wizardPage2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).BeginInit();
            this.SuspendLayout();
            // 
            // wizard1
            // 
            this.wizard1.AutoValidate = System.Windows.Forms.AutoValidate.EnableAllowFocusChange;
            this.wizard1.Controls.Add(this.wizardPage1);
            this.wizard1.Controls.Add(this.wizardPage3);
            this.wizard1.Controls.Add(this.wizardPage2);
            this.wizard1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.wizard1.Font = System.Drawing.SystemFonts.MessageBoxFont;
            this.wizard1.Location = new System.Drawing.Point(0, 0);
            this.wizard1.Name = "wizard1";
            this.wizard1.Pages.AddRange(new Gui.Wizard.WizardPage[] {
            this.wizardPage1,
            this.wizardPage2,
            this.wizardPage3});
            this.wizard1.Size = new System.Drawing.Size(480, 388);
            this.wizard1.TabIndex = 0;
            this.wizard1.CloseFromCancel += new System.ComponentModel.CancelEventHandler(this.wizard1_CloseFromCancel);
            // 
            // wizardPage1
            // 
            this.wizardPage1.Controls.Add(this.rdoAuth_ClientCert);
            this.wizardPage1.Controls.Add(this.rdoAuth_Basic);
            this.wizardPage1.Controls.Add(this.rdoAuth_Integrated);
            this.wizardPage1.Controls.Add(this.rdoAuth_None);
            this.wizardPage1.Controls.Add(this.grpBoxAuth);
            this.wizardPage1.Controls.Add(this.txtServer);
            this.wizardPage1.Controls.Add(this.label1);
            this.wizardPage1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.wizardPage1.IsFinishPage = false;
            this.wizardPage1.Location = new System.Drawing.Point(0, 0);
            this.wizardPage1.Name = "wizardPage1";
            this.wizardPage1.Size = new System.Drawing.Size(480, 340);
            this.wizardPage1.TabIndex = 1;
            this.wizardPage1.ShowFromBack += new System.EventHandler(this.wizardPage1_ShowFromBack);
            this.wizardPage1.CloseFromNext += new Gui.Wizard.PageEventHandler(this.wizardPage1_CloseFromNext);
            // 
            // rdoAuth_ClientCert
            // 
            this.rdoAuth_ClientCert.AutoSize = true;
            this.rdoAuth_ClientCert.Location = new System.Drawing.Point(16, 150);
            this.rdoAuth_ClientCert.Name = "rdoAuth_ClientCert";
            this.rdoAuth_ClientCert.Size = new System.Drawing.Size(286, 17);
            this.rdoAuth_ClientCert.TabIndex = 7;
            this.rdoAuth_ClientCert.Text = TracExplorer.Common.CommonResources.GetString("Label_ClientCertificateAuthentication");
            this.rdoAuth_ClientCert.UseVisualStyleBackColor = true;
            this.rdoAuth_ClientCert.CheckedChanged += new System.EventHandler(this.rdoAuth_ClientCert_CheckedChanged);
            // 
            // rdoAuth_Basic
            // 
            this.rdoAuth_Basic.AutoSize = true;
            this.rdoAuth_Basic.Location = new System.Drawing.Point(16, 122);
            this.rdoAuth_Basic.Name = "rdoAuth_Basic";
            this.rdoAuth_Basic.Size = new System.Drawing.Size(122, 17);
            this.rdoAuth_Basic.TabIndex = 6;
            this.rdoAuth_Basic.Text = TracExplorer.Common.CommonResources.GetString("Label_BasicAuthentication");
            this.rdoAuth_Basic.UseVisualStyleBackColor = true;
            this.rdoAuth_Basic.CheckedChanged += new System.EventHandler(this.rdoAuth_Basic_CheckedChanged);
            // 
            // rdoAuth_Integrated
            // 
            this.rdoAuth_Integrated.AutoSize = true;
            this.rdoAuth_Integrated.Location = new System.Drawing.Point(16, 94);
            this.rdoAuth_Integrated.Name = "rdoAuth_Integrated";
            this.rdoAuth_Integrated.Size = new System.Drawing.Size(150, 17);
            this.rdoAuth_Integrated.TabIndex = 5;
            this.rdoAuth_Integrated.Text = TracExplorer.Common.CommonResources.GetString("Label_IntegratedAuthentication");
            this.rdoAuth_Integrated.UseVisualStyleBackColor = true;
            this.rdoAuth_Integrated.CheckedChanged += new System.EventHandler(this.rdoAuth_Integrated_CheckedChanged);
            // 
            // rdoAuth_None
            // 
            this.rdoAuth_None.AutoSize = true;
            this.rdoAuth_None.Checked = true;
            this.rdoAuth_None.Location = new System.Drawing.Point(16, 66);
            this.rdoAuth_None.Name = "rdoAuth_None";
            this.rdoAuth_None.Size = new System.Drawing.Size(128, 17);
            this.rdoAuth_None.TabIndex = 4;
            this.rdoAuth_None.TabStop = true;
            this.rdoAuth_None.Text = TracExplorer.Common.CommonResources.GetString("Label_NoAuthentication");
            this.rdoAuth_None.UseVisualStyleBackColor = true;
            this.rdoAuth_None.CheckedChanged += new System.EventHandler(this.rdoAuth_None_CheckedChanged);
            // 
            // grpBoxAuth
            // 
            this.grpBoxAuth.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.grpBoxAuth.Controls.Add(this.txtPassword);
            this.grpBoxAuth.Controls.Add(this.label3);
            this.grpBoxAuth.Controls.Add(this.txtUsername);
            this.grpBoxAuth.Controls.Add(this.label2);
            this.grpBoxAuth.Enabled = false;
            this.grpBoxAuth.Location = new System.Drawing.Point(16, 184);
            this.grpBoxAuth.Name = "grpBoxAuth";
            this.grpBoxAuth.Size = new System.Drawing.Size(448, 140);
            this.grpBoxAuth.TabIndex = 3;
            this.grpBoxAuth.TabStop = false;
            this.grpBoxAuth.Text = TracExplorer.Common.CommonResources.GetString("Label_Authentication");
            // 
            // txtPassword
            // 
            this.txtPassword.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.txtPassword.Location = new System.Drawing.Point(12, 98);
            this.txtPassword.Name = "txtPassword";
            this.txtPassword.Size = new System.Drawing.Size(424, 21);
            this.txtPassword.TabIndex = 3;
            this.txtPassword.UseSystemPasswordChar = true;
            this.txtPassword.TextChanged += new System.EventHandler(this.ControlChangedEvent);
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(12, 79);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(53, 13);
            this.label3.TabIndex = 2;
            this.label3.Text = TracExplorer.Common.CommonResources.GetString("Label_Password");
            // 
            // txtUsername
            // 
            this.txtUsername.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.txtUsername.Location = new System.Drawing.Point(12, 42);
            this.txtUsername.Name = "txtUsername";
            this.txtUsername.Size = new System.Drawing.Size(424, 21);
            this.txtUsername.TabIndex = 1;
            this.txtUsername.TextChanged += new System.EventHandler(this.ControlChangedEvent);
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(12, 23);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(59, 13);
            this.label2.TabIndex = 0;
            this.label2.Text = TracExplorer.Common.CommonResources.GetString("Label_Username");
            // 
            // txtServer
            // 
            this.txtServer.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.txtServer.Location = new System.Drawing.Point(12, 25);
            this.txtServer.Name = "txtServer";
            this.txtServer.Size = new System.Drawing.Size(452, 21);
            this.txtServer.TabIndex = 1;
            this.txtServer.TextChanged += new System.EventHandler(this.ControlChangedEvent);
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(12, 9);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(50, 13);
            this.label1.TabIndex = 0;
            this.label1.Text = TracExplorer.Common.CommonResources.GetString("Label_TracURL");
            // 
            // wizardPage3
            // 
            this.wizardPage3.Controls.Add(this.chkSelectAll);
            this.wizardPage3.Controls.Add(this.lstTicketQueries);
            this.wizardPage3.Controls.Add(this.label4);
            this.wizardPage3.Dock = System.Windows.Forms.DockStyle.Fill;
            this.wizardPage3.IsFinishPage = true;
            this.wizardPage3.Location = new System.Drawing.Point(0, 0);
            this.wizardPage3.Name = "wizardPage3";
            this.wizardPage3.Size = new System.Drawing.Size(480, 340);
            this.wizardPage3.TabIndex = 3;
            this.wizardPage3.CloseFromNext += new Gui.Wizard.PageEventHandler(this.wizardPage3_CloseFromNext);
            this.wizardPage3.ShowFromNext += new System.EventHandler(this.wizardPage3_ShowFromNext);
            // 
            // chkSelectAll
            // 
            this.chkSelectAll.AutoSize = true;
            this.chkSelectAll.Location = new System.Drawing.Point(12, 35);
            this.chkSelectAll.Name = "chkSelectAll";
            this.chkSelectAll.Size = new System.Drawing.Size(118, 17);
            this.chkSelectAll.TabIndex = 0;
            this.chkSelectAll.Text = TracExplorer.Common.CommonResources.GetString("Label_SelectAll");
            this.chkSelectAll.UseVisualStyleBackColor = true;
            this.chkSelectAll.CheckedChanged += new System.EventHandler(this.chkSelectAll_CheckedChanged);
            // 
            // lstTicketQueries
            // 
            this.lstTicketQueries.CheckOnClick = true;
            this.lstTicketQueries.FormattingEnabled = true;
            this.lstTicketQueries.IntegralHeight = false;
            this.lstTicketQueries.Location = new System.Drawing.Point(12, 58);
            this.lstTicketQueries.Name = "lstTicketQueries";
            this.lstTicketQueries.Size = new System.Drawing.Size(456, 270);
            this.lstTicketQueries.TabIndex = 1;
            this.lstTicketQueries.SelectedValueChanged += new System.EventHandler(this.lstTicketQueries_SelectedValueChanged);
            // 
            // label4
            // 
            this.label4.Location = new System.Drawing.Point(12, 12);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(456, 15);
            this.label4.TabIndex = 2;
            this.label4.Text = TracExplorer.Common.CommonResources.GetString("Label_InitialQueriesHelp");
            // 
            // wizardPage2
            // 
            this.wizardPage2.Controls.Add(this.pictureBox1);
            this.wizardPage2.Controls.Add(this.lblError);
            this.wizardPage2.Controls.Add(this.lblStatus);
            this.wizardPage2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.wizardPage2.IsFinishPage = false;
            this.wizardPage2.Location = new System.Drawing.Point(0, 0);
            this.wizardPage2.Name = "wizardPage2";
            this.wizardPage2.Size = new System.Drawing.Size(480, 340);
            this.wizardPage2.TabIndex = 2;
            this.wizardPage2.ShowFromNext += new System.EventHandler(this.wizardPage2_ShowFromNext);
            // 
            // pictureBox1
            // 
            this.pictureBox1.Image = global::TracExplorer.Common.Properties.Resources.download_FTP_00;
            this.pictureBox1.Location = new System.Drawing.Point(62, 34);
            this.pictureBox1.Name = "pictureBox1";
            this.pictureBox1.Size = new System.Drawing.Size(272, 60);
            this.pictureBox1.SizeMode = System.Windows.Forms.PictureBoxSizeMode.AutoSize;
            this.pictureBox1.TabIndex = 2;
            this.pictureBox1.TabStop = false;
            // 
            // lblError
            // 
            this.lblError.Location = new System.Drawing.Point(12, 34);
            this.lblError.Name = "lblError";
            this.lblError.Size = new System.Drawing.Size(452, 300);
            this.lblError.TabIndex = 1;
            this.lblError.Text = "";
            // 
            // lblStatus
            // 
            this.lblStatus.AutoSize = true;
            this.lblStatus.Location = new System.Drawing.Point(12, 9);
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Size = new System.Drawing.Size(62, 13);
            this.lblStatus.TabIndex = 0;
            this.lblStatus.Text = TracExplorer.Common.CommonResources.GetString("Status_Checking");
            // 
            // AddNewServerForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.ClientSize = new System.Drawing.Size(480, 388);
            this.ControlBox = false;
            this.Controls.Add(this.wizard1);
            this.Font = System.Drawing.SystemFonts.MessageBoxFont;
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;

            this.Name = "AddNewServerForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = TracExplorer.Common.CommonResources.GetString("Title_AddNewTracServer");
            this.Load += new System.EventHandler(this.AddNewServerForm_Load);
            this.wizard1.ResumeLayout(false);
            this.wizardPage1.ResumeLayout(false);
            this.wizardPage1.PerformLayout();
            this.grpBoxAuth.ResumeLayout(false);
            this.grpBoxAuth.PerformLayout();
            this.wizardPage3.ResumeLayout(false);
            this.wizardPage3.PerformLayout();
            this.wizardPage2.ResumeLayout(false);
            this.wizardPage2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).EndInit();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TextBox txtServer;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.GroupBox grpBoxAuth;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.TextBox txtUsername;
        private System.Windows.Forms.TextBox txtPassword;
        private Gui.Wizard.Wizard wizard1;
        private Gui.Wizard.WizardPage wizardPage1;
        private Gui.Wizard.WizardPage wizardPage2;
        private System.Windows.Forms.Label lblError;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.PictureBox pictureBox1;
        private Gui.Wizard.WizardPage wizardPage3;
        private System.Windows.Forms.CheckedListBox lstTicketQueries;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.CheckBox chkSelectAll;
        private System.Windows.Forms.RadioButton rdoAuth_Basic;
        private System.Windows.Forms.RadioButton rdoAuth_Integrated;
        private System.Windows.Forms.RadioButton rdoAuth_None;
        private System.Windows.Forms.RadioButton rdoAuth_ClientCert;
    }
}