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
        private readonly string placementPath;
        private readonly Label formatNote;
        private bool updatingChecks;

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

        public AddNewProviderForm(ITracConnect tracConnect) : this(tracConnect, TracEnvironment.Default) { }

        internal AddNewProviderForm(ITracConnect tracConnect, TracEnvironment environment)
        {
            placementPath = environment.SettingsPath(UiSettingsPaths.ServerListWindowPath);
            tracExplorerControl = new TracExplorerControl(environment);
            InitializeComponent();
            Icon = TracExplorer.Common.TracExplorerIcon.Value;

            tracExplorerControl.TracConnect = tracConnect;
            errors = new ErrorProvider(components) { ContainerControl = this, BlinkStyle = ErrorBlinkStyle.NeverBlink };
            formatNote = DialogLayout.CreateNote(CommonResources.GetString("Note_SelectionFormat"));
            wizardPage2.Controls.Add(formatNote);
            foreach (Control control in wizardPage2.Controls)
                control.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            lstSelectionStatus.IntegralHeight = false;
            label4.AutoSize = true;
            chkSelectAll.TabIndex = 0;
            lstSelectionStatus.TabIndex = 1;
            textFormat.TabIndex = 2;
            chkSelectAll.BringToFront();
            wizardPage1.CloseFromNext += wizardPage1_CloseFromNext;
            wizardPage1.ShowFromBack += delegate { UpdateNavigation(); };
            wizardPage2.ShowFromNext += delegate { LayoutSelectionPage(); UpdateNavigation(); };
            wizardPage1.SizeChanged += delegate { LayoutQueryPage(); };
            wizardPage2.SizeChanged += delegate { LayoutSelectionPage(); };
            wizardPage2.DpiChangedAfterParent += delegate { LayoutSelectionPage(); };
            tracExplorerControl.SelectionChanged += delegate { UpdateNavigation(); };
            lstSelectionStatus.ItemCheck += SelectionItemCheck;
            textFormat.TextChanged += delegate
            {
                if (FieldValidation.GetError(textFormat).Length != 0)
                    FieldValidation.SetError(errors, textFormat, FormatError());
            };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            WindowPlacement.Restore(this, placementPath);
            wizard1.SizeNavigationButtons();
            LayoutQueryPage();
            LayoutSelectionPage();
            UpdateNavigation();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel) WindowPlacement.Save(this, placementPath);
        }

        private void LayoutQueryPage()
        {
            int edge = DialogLayout.Scale(this, 12);
            int gap = DialogLayout.Scale(this, 8);
            label1.Location = new Point(edge, edge);
            label1.MaximumSize = new Size(Math.Max(1, wizardPage1.ClientSize.Width - edge * 2), 0);
            int top = label1.Bottom + gap;
            tracExplorerControl.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            tracExplorerControl.SetBounds(0, top, wizardPage1.ClientSize.Width,
                Math.Max(0, wizardPage1.ClientSize.Height - top));
        }

        private void LayoutSelectionPage()
        {
            if (formatNote == null) return;
            int edge = DialogLayout.Scale(this, 12);
            int gap = DialogLayout.Scale(this, 8);
            int right = wizardPage2.ClientSize.Width - edge;
            int width = Math.Max(1, right - edge);
            label4.MaximumSize = new Size(width, 0);
            label4.Location = new Point(edge, edge);
            chkSelectAll.Location = new Point(edge, label4.Bottom + gap);
            int listTop = chkSelectAll.Bottom + DialogLayout.Scale(this, 4);
            lblFormat.Location = new Point(edge, 0);
            int formatRowHeight = DialogLayout.PlaceNote(lblFormat, formatNote, right);
            int bottomGap = DialogLayout.Scale(wizardPage2, 16);
            int formatTop = wizardPage2.ClientSize.Height - bottomGap - textFormat.Height;
            int labelTop = formatTop - gap - formatRowHeight;
            lblFormat.Top = labelTop;
            formatNote.Top += labelTop;
            textFormat.SetBounds(edge, formatTop, width, textFormat.Height);
            lstSelectionStatus.SetBounds(edge, listTop, width, Math.Max(0, labelTop - gap * 2 - listTop));
        }

        private void UpdateNavigation(int? checkedCount = null)
        {
            if (wizard1.Page == wizardPage1)
                wizard1.NextEnabled = tracExplorerControl.SelectedTicketQuery != null;
            else if (wizard1.Page == wizardPage2)
                wizard1.NextEnabled = (checkedCount ?? lstSelectionStatus.CheckedItems.Count) != 0;
        }

        private void chkSelectAll_CheckedChanged(object sender, EventArgs e)
        {
            if (updatingChecks) return;
            bool check = chkSelectAll.CheckState != CheckState.Unchecked;
            updatingChecks = true;
            try
            {
                for (int i = 0; i < lstSelectionStatus.Items.Count; i++)
                    lstSelectionStatus.SetItemChecked(i, check);
                chkSelectAll.CheckState = check ? CheckState.Checked : CheckState.Unchecked;
            }
            finally { updatingChecks = false; }
            UpdateNavigation();
        }

        private void SelectionItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (updatingChecks) return;
            int count = lstSelectionStatus.CheckedItems.Count;
            if (e.CurrentValue == CheckState.Checked) count--;
            if (e.NewValue == CheckState.Checked) count++;
            updatingChecks = true;
            try
            {
                chkSelectAll.CheckState = count == 0 ? CheckState.Unchecked :
                    count == lstSelectionStatus.Items.Count ? CheckState.Checked : CheckState.Indeterminate;
            }
            finally { updatingChecks = false; }
            UpdateNavigation(count);
        }

        private string FormatError()
        {
            return DialogLayout.FormatError(textFormat.Text, CommonResources.GetString("Validation_FormatRequired"));
        }

        private void wizardPage1_CloseFromNext(object sender, Gui.Wizard.PageEventArgs e)
        {
            TicketQueryArgs selectedQuery = tracExplorerControl.SelectedTicketQuery;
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
            if (lstSelectionStatus.CheckedItems.Count == 0)
            {
                e.Page = wizardPage2;
                return;
            }
            string formatError = FormatError();
            FieldValidation.SetError(errors, textFormat, formatError);
            if (formatError.Length != 0)
            {
                e.Page = wizardPage2;
                textFormat.Select();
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
