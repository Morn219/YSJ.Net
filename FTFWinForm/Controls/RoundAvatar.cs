using FTFWinForm.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;
using YSJ.Chat;

namespace FTFWinForm.Controls
{
    public  class RoundAvatar : Control
    {
        private Image? _avatarImage;
        private Color _borderColor = Color.LightGray;
        private int _borderWidth = 2;
        private bool _showOnlineStatus = true;
        private Color _onlineColor = Color.LimeGreen;
        private Color _offlineColor = Color.Gray;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
  
        public Contact? Owner
        {
            get;
            set
            { 
                field = value;
                _avatarImage = value?.AvatarImage;
                Invalidate();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Image? AvatarImage
        {
            get => _avatarImage;
            set
            {
                _avatarImage = value;
                Invalidate();
            }
        }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color BorderColor
        {
            get => _borderColor;
            set
            {
                _borderColor = value;
                Invalidate();
            }
        }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int BorderWidth
        {
            get => _borderWidth;
            set
            {
                _borderWidth = value;
                Invalidate();
            }
        }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ShowOnlineStatus
        {
            get => _showOnlineStatus;
            set
            {
                _showOnlineStatus = value;
                Invalidate();
            }
        }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color OnlineColor
        {
            get => _onlineColor;
            set
            {
                _onlineColor = value;
                Invalidate();
            }
        }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color OfflineColor
        {
            get => _offlineColor;
            set
            {
                _offlineColor = value;
                Invalidate();
            }
        }


        public RoundAvatar()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.DoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);

            this.BackColor = Color.Transparent;
            this.Size = new Size(50, 50);
            this.DoubleClick+=(_,_) =>
            {
                if (Owner is null) return;
               
                ContactForm.ShowDialog(Owner,this);
              
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            // 计算圆形区域
            int diameter = Math.Min(Width, Height) - _borderWidth;
            Rectangle rect = new(
                (Width - diameter) / 2,
                (Height - diameter) / 2,
                diameter,
                diameter
            );

            // 绘制头像
            if (_avatarImage != null)
            {
                // 创建圆形路径用于裁剪
                using GraphicsPath path = new();
                path.AddEllipse(rect);

                // 设置裁剪区域
                g.SetClip(path);

                // 绘制头像（居中缩放）
                g.DrawImage(_avatarImage, rect);

                g.ResetClip();
            }
            else
            {
                // 没有头像时显示默认图标
                using (SolidBrush brush = new(Color.LightGray))
                {
                    g.FillEllipse(brush, rect);
                }

                // 绘制默认头像图标
                using Font font = new("Segoe UI", diameter * 0.4f);
                string text = string.IsNullOrEmpty(Owner?.Name) ? "?" : Owner.Name[..1].ToUpper();
                SizeF textSize = g.MeasureString(text, font);

                using (SolidBrush brush = new(Color.White))
                {
                    g.DrawString(text, font, brush,
                        new PointF(
                            (Width - textSize.Width) / 2,
                            (Height - textSize.Height) / 2
                        ));
                }
            }

            // 绘制边框
            if (_borderWidth > 0)
            {
                using Pen pen = new(_borderColor, _borderWidth);
                g.DrawEllipse(pen, rect);
            }

        
        }
    }
}
