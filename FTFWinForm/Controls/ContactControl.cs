using FTFWinForm.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using YSJ.Chat;

namespace FTFWinForm.Controls
{
    public partial class ContactControl : UserControl
    {
        public event Action? Deleted;
        public ContactControl()
        {
            InitializeComponent();
        }
        [DisallowNull]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Contact? Contact
        {
            get;
            set
            {
                field = value;

                roundAvatar1.Owner = value;
                label1.Text = value.Name;
                label2.Text = value.Status;


            }
        }
        private void ContactControl_Load(object sender, EventArgs e)
        {

        }

        private async void 删除此联系人ToolStripMenuItem_Click(object sender, EventArgs e)
        { 
            if (Contact is null||Contact.IsSelf||this.Parent is null) return;
            ((FlowLayoutPanel)this.Parent).Controls.Remove(this);
            
            using FTFDbContext context = new();
            var tem = await context.Contacts.FindAsync(Contact.Id);
            if(tem is null) return;
            tem.IsDeleted = true;
            await context.SaveChangesAsync();
            Deleted?.Invoke();
        }
    }
}
