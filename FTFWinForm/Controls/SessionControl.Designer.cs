namespace FTFWinForm.Controls
{
    partial class SessionControl
    {
        /// <summary> 
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region 组件设计器生成的代码

        /// <summary> 
        /// 设计器支持所需的方法 - 不要修改
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent()
        {
            splitContainer1 = new SplitContainer();
            flowLayoutPanel1 = new FlowLayoutPanel();
            label_filetip = new Label();
            button5 = new Button();
            richTextBox1 = new RichTextBox();
            button4 = new Button();
            button3 = new Button();
            label1 = new Label();
            button2 = new Button();
            button1 = new Button();
            openFileDialog1 = new OpenFileDialog();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            SuspendLayout();
            // 
            // splitContainer1
            // 
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.IsSplitterFixed = true;
            splitContainer1.Location = new Point(0, 0);
            splitContainer1.Margin = new Padding(0);
            splitContainer1.Name = "splitContainer1";
            splitContainer1.Orientation = Orientation.Horizontal;
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(flowLayoutPanel1);
            splitContainer1.Panel1MinSize = 0;
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(label_filetip);
            splitContainer1.Panel2.Controls.Add(button5);
            splitContainer1.Panel2.Controls.Add(richTextBox1);
            splitContainer1.Panel2.Controls.Add(button4);
            splitContainer1.Panel2.Controls.Add(button3);
            splitContainer1.Panel2.Controls.Add(label1);
            splitContainer1.Panel2.Controls.Add(button2);
            splitContainer1.Panel2.Controls.Add(button1);
            splitContainer1.Panel2MinSize = 0;
            splitContainer1.Size = new Size(633, 655);
            splitContainer1.SplitterDistance = 470;
            splitContainer1.TabIndex = 0;
            // 
            // flowLayoutPanel1
            // 
            flowLayoutPanel1.AutoScroll = true;
            flowLayoutPanel1.BackColor = SystemColors.Control;
            flowLayoutPanel1.Dock = DockStyle.Fill;
            flowLayoutPanel1.Location = new Point(0, 0);
            flowLayoutPanel1.Name = "flowLayoutPanel1";
            flowLayoutPanel1.Size = new Size(633, 470);
            flowLayoutPanel1.TabIndex = 0;
            flowLayoutPanel1.Scroll += flowLayoutPanel1_Scroll;
            // 
            // label_filetip
            // 
            label_filetip.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            label_filetip.AutoSize = true;
            label_filetip.Font = new Font("Microsoft YaHei UI", 6.75F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label_filetip.ForeColor = SystemColors.ControlDark;
            label_filetip.Location = new Point(12, 123);
            label_filetip.Name = "label_filetip";
            label_filetip.Size = new Size(0, 14);
            label_filetip.TabIndex = 8;
            // 
            // button5
            // 
            button5.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            button5.AutoSize = true;
            button5.Location = new Point(51, 147);
            button5.Name = "button5";
            button5.Size = new Size(90, 27);
            button5.TabIndex = 7;
            button5.Text = "关闭当前会话";
            button5.UseVisualStyleBackColor = true;
            button5.Click += button5_Click;
            // 
            // richTextBox1
            // 
            richTextBox1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            richTextBox1.Location = new Point(0, 0);
            richTextBox1.Name = "richTextBox1";
            richTextBox1.Size = new Size(630, 120);
            richTextBox1.TabIndex = 6;
            richTextBox1.Text = "";
            richTextBox1.KeyDown += richTextBox1_KeyDown;
            richTextBox1.PreviewKeyDown += richTextBox1_PreviewKeyDown;
            // 
            // button4
            // 
            button4.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            button4.AutoSize = true;
            button4.Location = new Point(157, 147);
            button4.Name = "button4";
            button4.Size = new Size(90, 27);
            button4.TabIndex = 5;
            button4.Text = "查找聊天记录";
            button4.UseVisualStyleBackColor = true;
            button4.Click += button4_Click;
            // 
            // button3
            // 
            button3.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            button3.AutoSize = true;
            button3.FlatAppearance.BorderColor = Color.FromArgb(255, 128, 0);
            button3.Location = new Point(253, 147);
            button3.Name = "button3";
            button3.Size = new Size(75, 29);
            button3.TabIndex = 4;
            button3.Text = "回到底部";
            button3.UseVisualStyleBackColor = true;
            button3.Click += button3_Click;
            // 
            // label1
            // 
            label1.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            label1.AutoSize = true;
            label1.Font = new Font("Microsoft YaHei UI", 14.25F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.Red;
            label1.Location = new Point(12, 145);
            label1.Name = "label1";
            label1.Size = new Size(33, 25);
            label1.TabIndex = 3;
            label1.Text = "\U0001f6dc";
            label1.ForeColorChanged += label1_ForeColorChanged;
            label1.Click += label1_Click;
            // 
            // button2
            // 
            button2.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            button2.AutoSize = true;
            button2.Enabled = false;
            button2.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            button2.Location = new Point(481, 145);
            button2.Name = "button2";
            button2.Size = new Size(38, 30);
            button2.TabIndex = 2;
            button2.Text = "📂";
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // button1
            // 
            button1.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            button1.AutoSize = true;
            button1.Enabled = false;
            button1.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            button1.Location = new Point(539, 145);
            button1.Name = "button1";
            button1.Size = new Size(70, 27);
            button1.TabIndex = 1;
            button1.Text = "发送";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // openFileDialog1
            // 
            openFileDialog1.FileName = "null";
            openFileDialog1.Title = "选择要发送的文件";
            // 
            // SessionControl
            // 
            AutoSize = true;
            Controls.Add(splitContainer1);
            Name = "SessionControl";
            Size = new Size(633, 655);
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            splitContainer1.Panel2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private SplitContainer splitContainer1;
        private Label label1;
        private Button button2;
        private Button button1;
        private OpenFileDialog openFileDialog1;
        private Button button4;
        private Button button3;
        private FlowLayoutPanel flowLayoutPanel1;
        private RichTextBox richTextBox1;
        private Button button5;
        private Label label_filetip;
    }
}
