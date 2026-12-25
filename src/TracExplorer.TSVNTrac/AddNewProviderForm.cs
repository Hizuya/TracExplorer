using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using TracExplorer.Common;

namespace TracExplorer.TSVNTrac
{
    public partial class AddNewProviderForm : Form
    {
        private string _parameters;
        private readonly ErrorProvider errors;

        public string Parameters
        {
            get { return _parameters; }
            set { _parameters = value; }
        }

        private Selection _selection = new Selection();

        public Selection Selection
        {
            get { return _selection; }
        }

        public AddNewProviderForm(ITracConnect tracConnect)
        {
            InitializeComponent();
            Icon = TracExplorer.Common.TracExplorerIcon.Value;

            tracExplorerControl.TracConnect = tracConnect;
            errors = new ErrorProvider(components) { ContainerControl = this, BlinkStyle = ErrorBlinkStyle.NeverBlink };
            errors.SetIconAlignment(tracExplorerControl, ErrorIconAlignment.MiddleLeft);
            errors.SetIconAlignment(lstSelectionStatus, ErrorIconAlignment.MiddleLeft);
            wizardPage1.CloseFromNext += wizardPage1_CloseFromNext;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            WindowPlacement.Restore(this, UiSettingsPaths.ServerListWindowPath);
            int gap = Math.Max(6, Font.Height / 2);
            int left = errors.Icon.Width + gap;
            foreach (Control field in new Control[] { tracExplorerControl, lstSelectionStatus })
                field.SetBounds(left, field.Top, field.Right - left, field.Height);
            label1.Left = left;
            label4.SetBounds(left, label4.Top, label4.Right - left, label4.Height);
            textFormat.SetBounds(left, textFormat.Top, wizardPage2.ClientSize.Width - left * 2, textFormat.Height);
            textFormat.Anchor |= AnchorStyles.Right;
            lblFormat.Location = new Point(left, textFormat.Top - lblFormat.Height - gap);
            chkSelectAll.Top = lblFormat.Top - chkSelectAll.Height - gap;
            lstSelectionStatus.Height = chkSelectAll.Top - gap - lstSelectionStatus.Top;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel) WindowPlacement.Save(this, UiSettingsPaths.ServerListWindowPath);
        }

        private void chkSelectAll_CheckedChanged(object sender, EventArgs e)
        {
            if (chkSelectAll.CheckState == CheckState.Checked)
            {
                for (int i = 0; i < lstSelectionStatus.Items.Count; i++)
                {
                    lstSelectionStatus.SetItemChecked(i, true);
                }
            }
            else if (chkSelectAll.CheckState == CheckState.Unchecked)
            {
                for (int i = 0; i < lstSelectionStatus.Items.Count; i++)
                {
                    lstSelectionStatus.SetItemChecked(i, false);
                }
            }
        }

        private void lstSelectionStatus_SelectedValueChanged(object sender, EventArgs e)
        {
            int count = 0;

            for (int i = 0; i < lstSelectionStatus.Items.Count; i++)
            {
                if (lstSelectionStatus.GetItemChecked(i))
                {
                    count++;
                }
            }
            if (count == 0)
            {
                chkSelectAll.CheckState = CheckState.Unchecked;
            }
            else if (count == lstSelectionStatus.Items.Count)
            {
                chkSelectAll.CheckState = CheckState.Checked;
            }
            else
            {
                chkSelectAll.CheckState = CheckState.Indeterminate;
            }
        }

        private void wizardPage1_CloseFromNext(object sender, Gui.Wizard.PageEventArgs e)
        {
            TicketQueryArgs selectedQuery = tracExplorerControl.SelectedTicketQuery;
            FieldValidation.SetError(errors, tracExplorerControl, label1,
                selectedQuery == null ? Resources.Label_PleaseSelectTicketQuery : "",
                selectedQuery == null ? "" : Resources.Label_PleaseSelectTicketQuery);
            if (selectedQuery == null)
            {
                e.Page = wizardPage1;
                tracExplorerControl.Select();
                return;
            }

            Parameters = string.Format("<TSVNTrac server=\"{0}\" ticketquery=\"{1}\"/>", selectedQuery.ServerDetails.Server, selectedQuery.TicketQuery.Name);
        }

        private void wizardPage2_CloseFromNext(object sender, Gui.Wizard.PageEventArgs e)
        {
            bool missingSelections = lstSelectionStatus.CheckedItems.Count == 0;
            bool missingFormat = String.IsNullOrWhiteSpace(textFormat.Text);
            FieldValidation.SetError(errors, lstSelectionStatus, label4,
                missingSelections ? CommonResources.GetString("Validation_SelectionRequired") : "",
                missingSelections ? "" : Resources.Label_ProviderSelectionHelp);
            FieldValidation.SetError(errors, textFormat, lblFormat,
                missingFormat ? CommonResources.GetString("Validation_FormatRequired") : "", Resources.Label_Format);
            if (missingSelections || missingFormat)
            {
                e.Page = wizardPage2;
                (missingSelections ? (Control)lstSelectionStatus : textFormat).Select();
                return;
            }

            // Add selected status selection
            _selection.Format = textFormat.Text;

            _selection.Items.Clear();
            foreach (String selection in lstSelectionStatus.CheckedItems)
            {
                _selection.Items.Add(selection);
            }
        }

        private void wizard1_Load(object sender, EventArgs e)
        {
            List<String> selectionList = new List<String>();

            textFormat.Text = "{0} #{1}: {2}\\n";

            selectionList.Add("closed");
            selectionList.Add("closes");
            selectionList.Add("fix");
            selectionList.Add("fixed");
            selectionList.Add("fixes");
            selectionList.Add("addresses");
            selectionList.Add("re");
            selectionList.Add("references");
            selectionList.Add("refs");
            selectionList.Add("see");

            lstSelectionStatus.BeginUpdate();
            lstSelectionStatus.Items.Clear();
            lstSelectionStatus.Items.AddRange(selectionList.ToArray());
            lstSelectionStatus.EndUpdate();
        }

    }
}
