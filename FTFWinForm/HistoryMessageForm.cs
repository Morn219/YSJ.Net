using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace FTFWinForm
{
    public partial class HistoryMessageForm : Form
    {
        static HistoryMessageForm? s_share;

        public static DateTime? ShowShareDialog()
        {
            s_share ??= new();
            s_share._isConfirm = false;
            s_share.monthCalendar1.SetDate(DateTime.Now);
            s_share.ShowDialog(MainForm.s_GlobalForm);
            if (s_share._isConfirm)
            {

                return s_share.monthCalendar1.SelectionStart;
            }
            else return null;
        }

        bool _isConfirm;
        public HistoryMessageForm()
        {
            InitializeComponent();
        }

        private void HistoryMessageForm_Load(object sender, EventArgs e)
        {

        }

        private void button1_Click(object sender, EventArgs e)
        {
            _isConfirm = true;
            Close();
        }
    }
}
