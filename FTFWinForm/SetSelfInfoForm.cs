using FTFWinForm.Controls;
using FTFWinForm.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using YSJ.Chat;

namespace FTFWinForm
{
    public partial class SetSelfInfoForm : Form
    {
        static SetSelfInfoForm? s_share;

        string? _avatar;
        public static bool ShowShareDialog(Contact contact)
        {
            s_share ??= new();
            s_share._isConfirm = false;
            s_share.roundAvatar1.Name=contact.Name;
            s_share.textBox1.Text=contact.Name;
            s_share.richTextBox1.Text = contact.Status;
           
            s_share.roundAvatar1.AvatarImage = contact.AvatarImage;
            
            
            s_share.ShowDialog(MainForm.s_GlobalForm);

            if (s_share._isConfirm)
            {
                s_share.SetValueToContact(contact);
               
            }
            s_share.roundAvatar1.AvatarImage?.Dispose();
            s_share.roundAvatar1.AvatarImage = null;
            s_share._avatar = null;
            return s_share._isConfirm;
        }

        bool _isConfirm;
        public bool IsConfirm=> _isConfirm;
        public void SetValueToContact(Contact contact)
        {
            contact.Name =textBox1.Text;
            contact.Status = richTextBox1.Text;
            if(_avatar is not null) contact.Avatar = _avatar;
        }
        public SetSelfInfoForm()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            _isConfirm = true;
            if(this==s_share) Close();
            else this.Visible= false;
        }

        private void roundAvatar1_DoubleClick(object sender, EventArgs e)
        {
            if (openFileDialog1.ShowDialog() == DialogResult.OK)
            {
                string filePath = openFileDialog1.FileName;
                try
                {
                    if (new FileInfo(filePath).Length > 1024 * 15) return;

                    _avatar = Convert.ToBase64String(File.ReadAllBytes(filePath));
                }
                catch (Exception)
                {
                    return;
                }
                var old = roundAvatar1.AvatarImage;
                roundAvatar1.AvatarImage = Image.FromFile(filePath);
                old?.Dispose();

            }
        }
    }
}
