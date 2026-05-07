using FTFWinForm.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using YSJ.Chat;

namespace FTFWinForm
{
    public partial class ContactForm : Form
    {
        static ContactForm? s_share;
        static bool s_isShowing;
        public ContactForm()
        {
            InitializeComponent();
            StartPosition = FormStartPosition.CenterParent;
        }
        public static void ShowDialog(Contact contact) => ShowDialog(contact, MainForm.s_GlobalForm);
        public static void ShowDialog(Contact contact, IWin32Window? owner)
        {
            if (s_isShowing is true) return;
            s_isShowing = true;
            s_share ??= new();
            string title = s_share.Text;
            s_share.Text = contact.Name;
            s_share.roundAvatar1.Owner = contact;
            s_share.textBox1.Text = contact.Name;
            s_share.textBox2.Text = contact.Status;

            s_share.ShowDialog(owner);


            s_share.Text = title;
            s_share.roundAvatar1.Owner = null;
            s_share.textBox1.Text = null;
            s_share.textBox2.Text = null;
            s_isShowing = false;
        }

       
    }
}
