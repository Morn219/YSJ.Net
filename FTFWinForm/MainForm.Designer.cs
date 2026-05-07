namespace FTFWinForm
{
    partial class MainForm
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
            tabControl1 = new TabControl();
            tabPage_Sessions = new TabPage();
            tabControl2 = new TabControl();
            tabPage_Contacts = new TabPage();
            flowLayoutPanel1 = new FlowLayoutPanel();
            button1 = new Button();
            tabPage_settings = new TabPage();
            label7 = new Label();
            richTextBox1 = new RichTextBox();
            groupBox2 = new GroupBox();
            textBox_filePath = new TextBox();
            textBox_messagePath = new TextBox();
            label4 = new Label();
            label3 = new Label();
            groupBox1 = new GroupBox();
            textBox_TURNPort = new TextBox();
            label8 = new Label();
            checkBox_linker = new CheckBox();
            checkBox_lanlinker = new CheckBox();
            richTextBox_linkerPublic = new RichTextBox();
            label6 = new Label();
            textBox_linker_linkPort = new TextBox();
            label5 = new Label();
            textBox_linkerPort = new TextBox();
            label2 = new Label();
            textBox_linkerAddress = new TextBox();
            label1 = new Label();
            toolTip1 = new ToolTip(components);
            tabControl1.SuspendLayout();
            tabPage_Sessions.SuspendLayout();
            tabPage_Contacts.SuspendLayout();
            tabPage_settings.SuspendLayout();
            groupBox2.SuspendLayout();
            groupBox1.SuspendLayout();
            SuspendLayout();
            // 
            // tabControl1
            // 
            tabControl1.Alignment = TabAlignment.Left;
            tabControl1.Controls.Add(tabPage_Sessions);
            tabControl1.Controls.Add(tabPage_Contacts);
            tabControl1.Controls.Add(tabPage_settings);
            tabControl1.Dock = DockStyle.Fill;
            tabControl1.Location = new Point(0, 0);
            tabControl1.Multiline = true;
            tabControl1.Name = "tabControl1";
            tabControl1.SelectedIndex = 0;
            tabControl1.ShowToolTips = true;
            tabControl1.Size = new Size(711, 667);
            tabControl1.TabIndex = 0;
            // 
            // tabPage_Sessions
            // 
            tabPage_Sessions.BackColor = SystemColors.Control;
            tabPage_Sessions.Controls.Add(tabControl2);
            tabPage_Sessions.Location = new Point(26, 4);
            tabPage_Sessions.Name = "tabPage_Sessions";
            tabPage_Sessions.Padding = new Padding(3);
            tabPage_Sessions.RightToLeft = RightToLeft.No;
            tabPage_Sessions.Size = new Size(681, 659);
            tabPage_Sessions.TabIndex = 0;
            tabPage_Sessions.Text = "会话";
            // 
            // tabControl2
            // 
            tabControl2.Dock = DockStyle.Fill;
            tabControl2.Location = new Point(3, 3);
            tabControl2.Name = "tabControl2";
            tabControl2.SelectedIndex = 0;
            tabControl2.Size = new Size(675, 653);
            tabControl2.TabIndex = 0;
            // 
            // tabPage_Contacts
            // 
            tabPage_Contacts.BackColor = SystemColors.Control;
            tabPage_Contacts.Controls.Add(flowLayoutPanel1);
            tabPage_Contacts.Controls.Add(button1);
            tabPage_Contacts.Location = new Point(26, 4);
            tabPage_Contacts.Name = "tabPage_Contacts";
            tabPage_Contacts.Padding = new Padding(3);
            tabPage_Contacts.Size = new Size(681, 659);
            tabPage_Contacts.TabIndex = 1;
            tabPage_Contacts.Text = "联系人";
            // 
            // flowLayoutPanel1
            // 
            flowLayoutPanel1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            flowLayoutPanel1.Location = new Point(3, 41);
            flowLayoutPanel1.Name = "flowLayoutPanel1";
            flowLayoutPanel1.Padding = new Padding(0, 0, 0, 3);
            flowLayoutPanel1.Size = new Size(649, 615);
            flowLayoutPanel1.TabIndex = 1;
            // 
            // button1
            // 
            button1.AutoSize = true;
            button1.Location = new Point(6, 8);
            button1.Name = "button1";
            button1.Size = new Size(34, 27);
            button1.TabIndex = 0;
            button1.Text = "➕";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // tabPage_settings
            // 
            tabPage_settings.BackColor = SystemColors.Control;
            tabPage_settings.Controls.Add(label7);
            tabPage_settings.Controls.Add(richTextBox1);
            tabPage_settings.Controls.Add(groupBox2);
            tabPage_settings.Controls.Add(groupBox1);
            tabPage_settings.Location = new Point(26, 4);
            tabPage_settings.Name = "tabPage_settings";
            tabPage_settings.Size = new Size(681, 659);
            tabPage_settings.TabIndex = 2;
            tabPage_settings.Text = "设置";
            // 
            // label7
            // 
            label7.AutoSize = true;
            label7.Location = new Point(23, 467);
            label7.Name = "label7";
            label7.Size = new Size(224, 17);
            label7.TabIndex = 3;
            label7.Text = "下方为你的公钥，快复制分享给其他人吧";
            // 
            // richTextBox1
            // 
            richTextBox1.Location = new Point(23, 487);
            richTextBox1.Name = "richTextBox1";
            richTextBox1.ReadOnly = true;
            richTextBox1.Size = new Size(533, 133);
            richTextBox1.TabIndex = 2;
            richTextBox1.Text = "";
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(textBox_filePath);
            groupBox2.Controls.Add(textBox_messagePath);
            groupBox2.Controls.Add(label4);
            groupBox2.Controls.Add(label3);
            groupBox2.Location = new Point(23, 317);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(394, 132);
            groupBox2.TabIndex = 1;
            groupBox2.TabStop = false;
            groupBox2.Text = "消息存储";
            // 
            // textBox_filePath
            // 
            textBox_filePath.Location = new Point(114, 74);
            textBox_filePath.Name = "textBox_filePath";
            textBox_filePath.Size = new Size(208, 23);
            textBox_filePath.TabIndex = 3;
            textBox_filePath.TextChanged += textBox_filePath_TextChanged;
            // 
            // textBox_messagePath
            // 
            textBox_messagePath.Location = new Point(114, 27);
            textBox_messagePath.Name = "textBox_messagePath";
            textBox_messagePath.Size = new Size(208, 23);
            textBox_messagePath.TabIndex = 2;
            textBox_messagePath.TextChanged += textBox_messagePath_TextChanged;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(18, 77);
            label4.Name = "label4";
            label4.Size = new Size(92, 17);
            label4.TabIndex = 1;
            label4.Text = "文件存储目录：";
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(18, 30);
            label3.Name = "label3";
            label3.Size = new Size(92, 17);
            label3.TabIndex = 0;
            label3.Text = "消息文件路径：";
            // 
            // groupBox1
            // 
            groupBox1.Controls.Add(textBox_TURNPort);
            groupBox1.Controls.Add(label8);
            groupBox1.Controls.Add(checkBox_linker);
            groupBox1.Controls.Add(checkBox_lanlinker);
            groupBox1.Controls.Add(richTextBox_linkerPublic);
            groupBox1.Controls.Add(label6);
            groupBox1.Controls.Add(textBox_linker_linkPort);
            groupBox1.Controls.Add(label5);
            groupBox1.Controls.Add(textBox_linkerPort);
            groupBox1.Controls.Add(label2);
            groupBox1.Controls.Add(textBox_linkerAddress);
            groupBox1.Controls.Add(label1);
            groupBox1.Location = new Point(23, 32);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(650, 262);
            groupBox1.TabIndex = 0;
            groupBox1.TabStop = false;
            groupBox1.Text = "连接器：";
            // 
            // textBox_TURNPort
            // 
            textBox_TURNPort.Location = new Point(574, 73);
            textBox_TURNPort.Name = "textBox_TURNPort";
            textBox_TURNPort.Size = new Size(70, 23);
            textBox_TURNPort.TabIndex = 15;
            textBox_TURNPort.TextChanged += textBox_TURNPort_TextChanged;
            // 
            // label8
            // 
            label8.AutoSize = true;
            label8.Location = new Point(514, 76);
            label8.Name = "label8";
            label8.Size = new Size(68, 17);
            label8.TabIndex = 14;
            label8.Text = "中继端口：";
            // 
            // checkBox_linker
            // 
            checkBox_linker.AutoSize = true;
            checkBox_linker.Location = new Point(18, 72);
            checkBox_linker.Name = "checkBox_linker";
            checkBox_linker.Size = new Size(51, 21);
            checkBox_linker.TabIndex = 13;
            checkBox_linker.Text = "公网";
            checkBox_linker.UseVisualStyleBackColor = true;
            checkBox_linker.CheckedChanged += checkBox_linker_CheckedChanged;
            // 
            // checkBox_lanlinker
            // 
            checkBox_lanlinker.AutoSize = true;
            checkBox_lanlinker.Location = new Point(18, 34);
            checkBox_lanlinker.Name = "checkBox_lanlinker";
            checkBox_lanlinker.Size = new Size(63, 21);
            checkBox_lanlinker.TabIndex = 12;
            checkBox_lanlinker.Text = "局域网";
            checkBox_lanlinker.UseVisualStyleBackColor = true;
            checkBox_lanlinker.CheckedChanged += checkBox_lanlinker_CheckedChanged;
            // 
            // richTextBox_linkerPublic
            // 
            richTextBox_linkerPublic.Location = new Point(161, 131);
            richTextBox_linkerPublic.Name = "richTextBox_linkerPublic";
            richTextBox_linkerPublic.Size = new Size(372, 125);
            richTextBox_linkerPublic.TabIndex = 11;
            richTextBox_linkerPublic.Text = "";
            richTextBox_linkerPublic.TextChanged += richTextBox_linkerPublic_TextChanged;
            // 
            // label6
            // 
            label6.AutoSize = true;
            label6.Location = new Point(75, 134);
            label6.Name = "label6";
            label6.Size = new Size(80, 17);
            label6.TabIndex = 10;
            label6.Text = "服务器公钥：";
            // 
            // textBox_linker_linkPort
            // 
            textBox_linker_linkPort.Location = new Point(432, 73);
            textBox_linker_linkPort.Name = "textBox_linker_linkPort";
            textBox_linker_linkPort.Size = new Size(76, 23);
            textBox_linker_linkPort.TabIndex = 9;
            textBox_linker_linkPort.TextChanged += textBox_linker_linkPort_TextChanged;
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Location = new Point(370, 76);
            label5.Name = "label5";
            label5.Size = new Size(68, 17);
            label5.TabIndex = 8;
            label5.Text = "链接端口：";
            // 
            // textBox_linkerPort
            // 
            textBox_linkerPort.Location = new Point(300, 73);
            textBox_linkerPort.Name = "textBox_linkerPort";
            textBox_linkerPort.Size = new Size(64, 23);
            textBox_linkerPort.TabIndex = 7;
            textBox_linkerPort.TextChanged += textBox_linkerPort_TextChanged;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(239, 76);
            label2.Name = "label2";
            label2.Size = new Size(68, 17);
            label2.TabIndex = 6;
            label2.Text = "服务端口：";
            // 
            // textBox_linkerAddress
            // 
            textBox_linkerAddress.Location = new Point(114, 73);
            textBox_linkerAddress.Name = "textBox_linkerAddress";
            textBox_linkerAddress.Size = new Size(120, 23);
            textBox_linkerAddress.TabIndex = 5;
            textBox_linkerAddress.TextChanged += textBox_linkerAddress_TextChanged;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(75, 73);
            label1.Name = "label1";
            label1.Size = new Size(44, 17);
            label1.TabIndex = 4;
            label1.Text = "地址：";
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(711, 667);
            Controls.Add(tabControl1);
            Icon = (Icon)resources.GetObject("$this.Icon");
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "FTF";
            Load += Main_Load;
            tabControl1.ResumeLayout(false);
            tabPage_Sessions.ResumeLayout(false);
            tabPage_Contacts.ResumeLayout(false);
            tabPage_Contacts.PerformLayout();
            tabPage_settings.ResumeLayout(false);
            tabPage_settings.PerformLayout();
            groupBox2.ResumeLayout(false);
            groupBox2.PerformLayout();
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private TabControl tabControl1;
        private TabPage tabPage_Sessions;
        private TabPage tabPage_Contacts;
        private ToolTip toolTip1;
        private TabPage tabPage_settings;
        private Button button1;
        private FlowLayoutPanel flowLayoutPanel1;
        private TabControl tabControl2;
        private GroupBox groupBox1;
        private TextBox textBox_linkerAddress;
        private Label label1;
        private GroupBox groupBox2;
        private Label label4;
        private Label label3;
        private TextBox textBox_linkerPort;
        private Label label2;
        private TextBox textBox_filePath;
        private TextBox textBox_messagePath;
        private RichTextBox richTextBox_linkerPublic;
        private Label label6;
        private TextBox textBox_linker_linkPort;
        private Label label5;
        private Label label7;
        private RichTextBox richTextBox1;
        private CheckBox checkBox_linker;
        private CheckBox checkBox_lanlinker;
        private Label label8;
        private TextBox textBox_TURNPort;
    }
}
