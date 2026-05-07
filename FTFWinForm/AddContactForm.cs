using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using YSJ.Net;

namespace FTFWinForm
{
    public partial class AddContactForm : Form
    {

        static AddContactForm? s_share;
        bool _isConfirm;
        public static string? ShowShareDialog()
        {
            s_share ??= new();
            s_share._isConfirm = false;
            s_share.richTextBox1.Text = string.Empty;
            s_share.ShowDialog(MainForm.s_GlobalForm);
            if (s_share._isConfirm)
            {

                return s_share.richTextBox1.Text;
            }
            else return null;
        }

        public AddContactForm()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            
            try
            {
                var a = ECDsa.Create();
                a.ImportFromPem(richTextBox1.Text);
            
                if (a.ExportParameters(false).Curve.Oid.FriendlyName!=GlobalExtension.s_curve.Oid.FriendlyName) throw new Exception();
                richTextBox1.Text = a.ExportSubjectPublicKeyInfoPem();
            }
            catch (Exception)
            {
                MessageBox.Show("公钥格式有误，请重新输入");
                return;
            }
            _isConfirm = true;
            Close();
        }
    }
}
