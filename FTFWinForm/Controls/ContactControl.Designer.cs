namespace FTFWinForm.Controls
{
    partial class ContactControl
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
            components = new System.ComponentModel.Container();
            label1 = new Label();
            label2 = new Label();
            roundAvatar1 = new RoundAvatar();
            contextMenuStrip1 = new ContextMenuStrip(components);
            删除此联系人ToolStripMenuItem = new ToolStripMenuItem();
            contextMenuStrip1.SuspendLayout();
            SuspendLayout();
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(129, 11);
            label1.Name = "label1";
            label1.Size = new Size(43, 17);
            label1.TabIndex = 1;
            label1.Text = "label1";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(129, 44);
            label2.Name = "label2";
            label2.Size = new Size(43, 17);
            label2.TabIndex = 2;
            label2.Text = "label2";
            // 
            // roundAvatar1
            // 
            roundAvatar1.AvatarImage = null;
            roundAvatar1.BackColor = Color.Transparent;
            roundAvatar1.BorderColor = Color.LightGray;
            roundAvatar1.BorderWidth = 2;
            roundAvatar1.Location = new Point(0, 0);
            roundAvatar1.Name = "roundAvatar1";
            roundAvatar1.OfflineColor = Color.Gray;
            roundAvatar1.OnlineColor = Color.LimeGreen;
            roundAvatar1.ShowOnlineStatus = true;
            roundAvatar1.Size = new Size(75, 75);
            roundAvatar1.TabIndex = 3;
            roundAvatar1.Text = "roundAvatar1";
            // 
            // contextMenuStrip1
            // 
            contextMenuStrip1.Items.AddRange(new ToolStripItem[] { 删除此联系人ToolStripMenuItem });
            contextMenuStrip1.Name = "contextMenuStrip1";
            contextMenuStrip1.Size = new Size(181, 48);
            // 
            // 删除此联系人ToolStripMenuItem
            // 
            删除此联系人ToolStripMenuItem.Name = "删除此联系人ToolStripMenuItem";
            删除此联系人ToolStripMenuItem.Size = new Size(180, 22);
            删除此联系人ToolStripMenuItem.Text = "删除此联系人";
            删除此联系人ToolStripMenuItem.Click += 删除此联系人ToolStripMenuItem_Click;
            // 
            // ContactControl
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            BorderStyle = BorderStyle.Fixed3D;
            ContextMenuStrip = contextMenuStrip1;
            Controls.Add(roundAvatar1);
            Controls.Add(label2);
            Controls.Add(label1);
            Name = "ContactControl";
            Size = new Size(423, 79);
            Load += ContactControl_Load;
            contextMenuStrip1.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion
        private Label label1;
        private Label label2;
        private RoundAvatar roundAvatar1;
        private ContextMenuStrip contextMenuStrip1;
        private ToolStripMenuItem 删除此联系人ToolStripMenuItem;
    }
}
