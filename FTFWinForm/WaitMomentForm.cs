using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace FTFWinForm
{
    public partial class WaitMomentForm : Form
    {
        readonly Func<WaitMomentForm,Task> _func;
        public WaitMomentForm(Func<WaitMomentForm,Task> func)
        {
            InitializeComponent();
            _func = func;
        }

        private void WaitMomentForm_Load(object sender, EventArgs e)
        {

        }

        private async void button1_Click(object sender, EventArgs e)
        {
            button1.BackColor = Color.Black;
            button1.Text = "wait a moment...";
            await _func(this);
        }
    }
}
