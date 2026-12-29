using System.ComponentModel;

namespace RDBExplorer.Forms
{
    partial class HashCalcForm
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
            MultiTabPage = new TabPage();
            splitContainer1 = new SplitContainer();
            MultiAlgCombo = new ComboBox();
            label3 = new Label();
            MultiInputTextBox = new TextBox();
            MultiOutputTypeCombo = new ComboBox();
            label4 = new Label();
            MultiOutputTextBox = new TextBox();
            SingleTabPage = new TabPage();
            SingleAlgCombo = new ComboBox();
            InputTextBox = new TextBox();
            HashHexTextBox = new TextBox();
            HashUnsignedTextBox = new TextBox();
            HashSignedTextBox = new TextBox();
            label1 = new Label();
            label2 = new Label();
            MainTabControl = new TabControl();
            LowercaseCheckBox = new CheckBox();
            UppercaseCheckBox = new CheckBox();
            InputCasePanel = new FlowLayoutPanel();
            MultiTabPage.SuspendLayout();
            ((ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            SingleTabPage.SuspendLayout();
            MainTabControl.SuspendLayout();
            InputCasePanel.SuspendLayout();
            SuspendLayout();
            // 
            // MultiTabPage
            // 
            MultiTabPage.Controls.Add(splitContainer1);
            MultiTabPage.Location = new Point(4, 29);
            MultiTabPage.Margin = new Padding(5, 4, 5, 4);
            MultiTabPage.Name = "MultiTabPage";
            MultiTabPage.Padding = new Padding(5, 4, 5, 4);
            MultiTabPage.Size = new Size(571, 99);
            MultiTabPage.TabIndex = 1;
            MultiTabPage.Text = "Multi";
            MultiTabPage.UseVisualStyleBackColor = true;
            // 
            // splitContainer1
            // 
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.FixedPanel = FixedPanel.Panel2;
            splitContainer1.Location = new Point(5, 4);
            splitContainer1.Margin = new Padding(5, 4, 5, 4);
            splitContainer1.Name = "splitContainer1";
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(MultiAlgCombo);
            splitContainer1.Panel1.Controls.Add(label3);
            splitContainer1.Panel1.Controls.Add(MultiInputTextBox);
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(MultiOutputTypeCombo);
            splitContainer1.Panel2.Controls.Add(label4);
            splitContainer1.Panel2.Controls.Add(MultiOutputTextBox);
            splitContainer1.Size = new Size(561, 91);
            splitContainer1.SplitterDistance = 343;
            splitContainer1.SplitterWidth = 6;
            splitContainer1.TabIndex = 0;
            // 
            // MultiAlgCombo
            // 
            MultiAlgCombo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            MultiAlgCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            MultiAlgCombo.FormattingEnabled = true;
            MultiAlgCombo.Location = new Point(181, 4);
            MultiAlgCombo.Margin = new Padding(3, 4, 3, 4);
            MultiAlgCombo.Name = "MultiAlgCombo";
            MultiAlgCombo.Size = new Size(157, 28);
            MultiAlgCombo.TabIndex = 7;
            MultiAlgCombo.SelectedIndexChanged += MultiAlgCombo_SelectedIndexChanged;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(5, 8);
            label3.Margin = new Padding(5, 0, 5, 0);
            label3.Name = "label3";
            label3.Size = new Size(176, 20);
            label3.TabIndex = 1;
            label3.Text = "Input: (one entry per line)";
            // 
            // MultiInputTextBox
            // 
            MultiInputTextBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            MultiInputTextBox.Location = new Point(0, 39);
            MultiInputTextBox.Margin = new Padding(5, 4, 5, 4);
            MultiInputTextBox.Multiline = true;
            MultiInputTextBox.Name = "MultiInputTextBox";
            MultiInputTextBox.ScrollBars = ScrollBars.Both;
            MultiInputTextBox.Size = new Size(338, 51);
            MultiInputTextBox.TabIndex = 2;
            MultiInputTextBox.WordWrap = false;
            MultiInputTextBox.TextChanged += MultiInputTextBox_TextChanged;
            // 
            // MultiOutputTypeCombo
            // 
            MultiOutputTypeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            MultiOutputTypeCombo.FormattingEnabled = true;
            MultiOutputTypeCombo.Items.AddRange(new object[] { "Hex", "Signed", "Unsigned" });
            MultiOutputTypeCombo.Location = new Point(67, 4);
            MultiOutputTypeCombo.Margin = new Padding(5, 4, 5, 4);
            MultiOutputTypeCombo.Name = "MultiOutputTypeCombo";
            MultiOutputTypeCombo.Size = new Size(124, 28);
            MultiOutputTypeCombo.TabIndex = 4;
            MultiOutputTypeCombo.SelectedIndexChanged += MultiOutputTypeCombo_SelectedIndexChanged;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(5, 8);
            label4.Margin = new Padding(5, 0, 5, 0);
            label4.Name = "label4";
            label4.Size = new Size(58, 20);
            label4.TabIndex = 3;
            label4.Text = "Output:";
            // 
            // MultiOutputTextBox
            // 
            MultiOutputTextBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            MultiOutputTextBox.Location = new Point(5, 39);
            MultiOutputTextBox.Margin = new Padding(5, 4, 5, 4);
            MultiOutputTextBox.Multiline = true;
            MultiOutputTextBox.Name = "MultiOutputTextBox";
            MultiOutputTextBox.ReadOnly = true;
            MultiOutputTextBox.ScrollBars = ScrollBars.Both;
            MultiOutputTextBox.Size = new Size(187, 51);
            MultiOutputTextBox.TabIndex = 5;
            // 
            // SingleTabPage
            // 
            SingleTabPage.Controls.Add(SingleAlgCombo);
            SingleTabPage.Controls.Add(InputTextBox);
            SingleTabPage.Controls.Add(HashHexTextBox);
            SingleTabPage.Controls.Add(HashUnsignedTextBox);
            SingleTabPage.Controls.Add(HashSignedTextBox);
            SingleTabPage.Controls.Add(label1);
            SingleTabPage.Controls.Add(label2);
            SingleTabPage.Location = new Point(4, 29);
            SingleTabPage.Margin = new Padding(5, 4, 5, 4);
            SingleTabPage.Name = "SingleTabPage";
            SingleTabPage.Padding = new Padding(5, 4, 5, 4);
            SingleTabPage.Size = new Size(570, 99);
            SingleTabPage.TabIndex = 0;
            SingleTabPage.Text = "Single";
            SingleTabPage.UseVisualStyleBackColor = true;
            // 
            // SingleAlgCombo
            // 
            SingleAlgCombo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            SingleAlgCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            SingleAlgCombo.FormattingEnabled = true;
            SingleAlgCombo.Location = new Point(400, 9);
            SingleAlgCombo.Margin = new Padding(3, 4, 3, 4);
            SingleAlgCombo.Name = "SingleAlgCombo";
            SingleAlgCombo.Size = new Size(157, 28);
            SingleAlgCombo.TabIndex = 6;
            SingleAlgCombo.SelectedIndexChanged += SingleAlgCombo_SelectedIndexChanged;
            // 
            // InputTextBox
            // 
            InputTextBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            InputTextBox.Location = new Point(67, 9);
            InputTextBox.Margin = new Padding(5, 4, 5, 4);
            InputTextBox.Name = "InputTextBox";
            InputTextBox.Size = new Size(323, 27);
            InputTextBox.TabIndex = 1;
            InputTextBox.TextChanged += InputTextBox_TextChanged;
            // 
            // HashHexTextBox
            // 
            HashHexTextBox.Location = new Point(401, 49);
            HashHexTextBox.Margin = new Padding(5, 4, 5, 4);
            HashHexTextBox.Name = "HashHexTextBox";
            HashHexTextBox.ReadOnly = true;
            HashHexTextBox.Size = new Size(157, 27);
            HashHexTextBox.TabIndex = 5;
            // 
            // HashUnsignedTextBox
            // 
            HashUnsignedTextBox.Location = new Point(234, 49);
            HashUnsignedTextBox.Margin = new Padding(5, 4, 5, 4);
            HashUnsignedTextBox.Name = "HashUnsignedTextBox";
            HashUnsignedTextBox.ReadOnly = true;
            HashUnsignedTextBox.Size = new Size(157, 27);
            HashUnsignedTextBox.TabIndex = 4;
            // 
            // HashSignedTextBox
            // 
            HashSignedTextBox.Location = new Point(67, 49);
            HashSignedTextBox.Margin = new Padding(5, 4, 5, 4);
            HashSignedTextBox.Name = "HashSignedTextBox";
            HashSignedTextBox.ReadOnly = true;
            HashSignedTextBox.Size = new Size(157, 27);
            HashSignedTextBox.TabIndex = 3;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(14, 13);
            label1.Margin = new Padding(5, 0, 5, 0);
            label1.Name = "label1";
            label1.Size = new Size(46, 20);
            label1.TabIndex = 0;
            label1.Text = "Input:";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(14, 53);
            label2.Margin = new Padding(5, 0, 5, 0);
            label2.Name = "label2";
            label2.Size = new Size(45, 20);
            label2.TabIndex = 2;
            label2.Text = "Hash:";
            // 
            // MainTabControl
            // 
            MainTabControl.Controls.Add(SingleTabPage);
            MainTabControl.Controls.Add(MultiTabPage);
            MainTabControl.Dock = DockStyle.Fill;
            MainTabControl.Location = new Point(0, 0);
            MainTabControl.Margin = new Padding(5, 4, 5, 4);
            MainTabControl.Name = "MainTabControl";
            MainTabControl.SelectedIndex = 0;
            MainTabControl.Size = new Size(578, 132);
            MainTabControl.TabIndex = 0;
            MainTabControl.SelectedIndexChanged += MainTabControl_SelectedIndexChanged;
            // 
            // LowercaseCheckBox
            // 
            LowercaseCheckBox.AutoSize = true;
            LowercaseCheckBox.Location = new Point(3, 3);
            LowercaseCheckBox.Name = "LowercaseCheckBox";
            LowercaseCheckBox.Padding = new Padding(0, 4, 8, 4);
            LowercaseCheckBox.Size = new Size(146, 32);
            LowercaseCheckBox.TabIndex = 1;
            LowercaseCheckBox.Text = "Lowercase input";
            LowercaseCheckBox.UseVisualStyleBackColor = true;
            LowercaseCheckBox.CheckedChanged += LowercaseCheckBox_CheckedChanged;
            // 
            // UppercaseCheckBox
            // 
            UppercaseCheckBox.AutoSize = true;
            UppercaseCheckBox.Location = new Point(155, 3);
            UppercaseCheckBox.Name = "UppercaseCheckBox";
            UppercaseCheckBox.Padding = new Padding(0, 4, 8, 4);
            UppercaseCheckBox.Size = new Size(147, 32);
            UppercaseCheckBox.TabIndex = 2;
            UppercaseCheckBox.Text = "Uppercase input";
            UppercaseCheckBox.UseVisualStyleBackColor = true;
            UppercaseCheckBox.CheckedChanged += UppercaseCheckBox_CheckedChanged;
            // 
            // InputCasePanel
            // 
            InputCasePanel.Controls.Add(LowercaseCheckBox);
            InputCasePanel.Controls.Add(UppercaseCheckBox);
            InputCasePanel.Dock = DockStyle.Bottom;
            InputCasePanel.Location = new Point(0, 132);
            InputCasePanel.Name = "InputCasePanel";
            InputCasePanel.Size = new Size(578, 28);
            InputCasePanel.TabIndex = 1;
            // 
            // HashCalcForm
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(578, 160);
            Controls.Add(MainTabControl);
            Controls.Add(InputCasePanel);
            Margin = new Padding(5, 4, 5, 4);
            Name = "HashCalcForm";
            Text = "Hash Calculator";
            MultiTabPage.ResumeLayout(false);
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel1.PerformLayout();
            splitContainer1.Panel2.ResumeLayout(false);
            splitContainer1.Panel2.PerformLayout();
            ((ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            SingleTabPage.ResumeLayout(false);
            SingleTabPage.PerformLayout();
            MainTabControl.ResumeLayout(false);
            InputCasePanel.ResumeLayout(false);
            InputCasePanel.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private TabPage MultiTabPage;
        private SplitContainer splitContainer1;
        private ComboBox MultiAlgCombo;
        private Label label3;
        private TextBox MultiInputTextBox;
        private ComboBox MultiOutputTypeCombo;
        private Label label4;
        private TextBox MultiOutputTextBox;
        private TabPage SingleTabPage;
        private ComboBox SingleAlgCombo;
        private TextBox InputTextBox;
        private TextBox HashHexTextBox;
        private TextBox HashUnsignedTextBox;
        private TextBox HashSignedTextBox;
        private Label label1;
        private Label label2;
        private TabControl MainTabControl;
        private FlowLayoutPanel InputCasePanel;
        private CheckBox LowercaseCheckBox;
        private CheckBox UppercaseCheckBox;
    }
}