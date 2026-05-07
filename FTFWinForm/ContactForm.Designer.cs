namespace FTFWinForm
{
    partial class ContactForm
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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(ContactForm));
            label1 = new Label();
            textBox1 = new TextBox();
            label2 = new Label();
            textBox2 = new TextBox();
            roundAvatar1 = new FTFWinForm.Controls.RoundAvatar();
            SuspendLayout();
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(12, 285);
            label1.Name = "label1";
            label1.Size = new Size(44, 17);
            label1.TabIndex = 1;
            label1.Text = "昵称：";
            // 
            // textBox1
            // 
            textBox1.Location = new Point(62, 271);
            textBox1.Multiline = true;
            textBox1.Name = "textBox1";
            textBox1.ReadOnly = true;
            textBox1.Size = new Size(203, 41);
            textBox1.TabIndex = 2;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(13, 343);
            label2.Name = "label2";
            label2.Size = new Size(44, 17);
            label2.TabIndex = 3;
            label2.Text = "签名：";
            // 
            // textBox2
            // 
            textBox2.Location = new Point(62, 337);
            textBox2.Multiline = true;
            textBox2.Name = "textBox2";
            textBox2.ReadOnly = true;
            textBox2.Size = new Size(203, 94);
            textBox2.TabIndex = 4;
            // 
            // roundAvatar1
            // 
            roundAvatar1.AvatarImage = null;
            roundAvatar1.BackColor = Color.Transparent;
            roundAvatar1.BorderColor = Color.LightGray;
            roundAvatar1.BorderWidth = 2;
            roundAvatar1.Dock = DockStyle.Top;
            roundAvatar1.Location = new Point(0, 0);
            roundAvatar1.Name = "roundAvatar1";
            roundAvatar1.OfflineColor = Color.Gray;
            roundAvatar1.OnlineColor = Color.LimeGreen;
            roundAvatar1.ShowOnlineStatus = true;
            roundAvatar1.Size = new Size(296, 255);
            roundAvatar1.TabIndex = 5;
            roundAvatar1.Text = "roundAvatar1";
            // 
            // ContactForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(296, 451);
            Controls.Add(roundAvatar1);
            Controls.Add(textBox2);
            Controls.Add(label2);
            Controls.Add(textBox1);
            Controls.Add(label1);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "ContactForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "ContactForm";
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion
        private Label label1;
        private TextBox textBox1;
        private Label label2;
        private TextBox textBox2;
        private Controls.RoundAvatar roundAvatar1;
    }
}