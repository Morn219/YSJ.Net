namespace FTFWinForm
{
    partial class SetSelfInfoForm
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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(SetSelfInfoForm));
            roundAvatar1 = new FTFWinForm.Controls.RoundAvatar();
            label1 = new Label();
            label2 = new Label();
            textBox1 = new TextBox();
            richTextBox1 = new RichTextBox();
            button1 = new Button();
            openFileDialog1 = new OpenFileDialog();
            SuspendLayout();
            // 
            // roundAvatar1
            // 
            roundAvatar1.AvatarImage = null;
            roundAvatar1.BackColor = Color.Transparent;
            roundAvatar1.BorderColor = Color.LightGray;
            roundAvatar1.BorderWidth = 2;
            roundAvatar1.Location = new Point(44, 12);
            roundAvatar1.Name = "roundAvatar1";
            roundAvatar1.OfflineColor = Color.Gray;
            roundAvatar1.OnlineColor = Color.LimeGreen;
            roundAvatar1.ShowOnlineStatus = true;
            roundAvatar1.Size = new Size(300, 300);
            roundAvatar1.TabIndex = 0;
            roundAvatar1.Text = "roundAvatar1";
            roundAvatar1.DoubleClick += roundAvatar1_DoubleClick;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(12, 331);
            label1.Name = "label1";
            label1.Size = new Size(44, 17);
            label1.TabIndex = 1;
            label1.Text = "昵称：";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(12, 408);
            label2.Name = "label2";
            label2.Size = new Size(44, 17);
            label2.TabIndex = 2;
            label2.Text = "签名：";
            // 
            // textBox1
            // 
            textBox1.Location = new Point(62, 328);
            textBox1.Name = "textBox1";
            textBox1.Size = new Size(270, 23);
            textBox1.TabIndex = 3;
            // 
            // richTextBox1
            // 
            richTextBox1.Location = new Point(62, 369);
            richTextBox1.Name = "richTextBox1";
            richTextBox1.Size = new Size(270, 96);
            richTextBox1.TabIndex = 4;
            richTextBox1.Text = "";
            // 
            // button1
            // 
            button1.AutoSize = true;
            button1.Location = new Point(148, 487);
            button1.Name = "button1";
            button1.Size = new Size(75, 27);
            button1.TabIndex = 5;
            button1.Text = "确定";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // openFileDialog1
            // 
            openFileDialog1.FileName = "选择头像";
            openFileDialog1.Filter = "图片文件 (*.jpg;*.jpeg;*.png;*.gif)|*.jpg;*.jpeg;*.png;*.gif|所有文件 (*.*)|*.*";
            // 
            // SetSelfInfoForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(377, 521);
            Controls.Add(button1);
            Controls.Add(richTextBox1);
            Controls.Add(textBox1);
            Controls.Add(label2);
            Controls.Add(label1);
            Controls.Add(roundAvatar1);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "SetSelfInfoForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "个人信息设置";
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Controls.RoundAvatar roundAvatar1;
        private Label label1;
        private Label label2;
        private TextBox textBox1;
        private RichTextBox richTextBox1;
        private Button button1;
        private OpenFileDialog openFileDialog1;
    }
}