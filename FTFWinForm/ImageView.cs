using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace FTFWinForm
{
    public partial class ImageView : Form
    {
        static ImageView? s_share;
        static bool s_isShowing;
        public static void ShowDialog(Image image) => ShowDialog(image, MainForm.s_GlobalForm);
        public static void ShowDialog(Image image, IWin32Window? owner)
        {
            if (s_isShowing) return;
            s_isShowing = true;
            s_share ??= new();
            s_share.pictureBox1.Image = image;

            s_share.ShowDialog(owner);

            s_share.pictureBox1.Image = null;
            s_isShowing = false;
        }

        public ImageView()
        {
            InitializeComponent();
            StartPosition = FormStartPosition.CenterParent;
        }

        private void ImageView_Load(object sender, EventArgs e)
        {


        }
    }
}
