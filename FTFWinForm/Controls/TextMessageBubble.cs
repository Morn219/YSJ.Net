using FTFWinForm.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Text;
using YSJ.Chat;
using static YSJ.Chat.ChatClient;

namespace FTFWinForm.Controls
{


        /// <summary>
        /// 可复制文本的消息气泡控件
        /// </summary>
        public class TextMessageBubble : Panel,IMessageControl
        {
            #region 控件成员
            private RoundAvatar _avatar;
            private Panel _bubblePanel;
            private RichTextBox _textBox;
            private Label _timeLabel;
            #endregion

            #region 属性
            private bool _isMyMessage = false;
            private Color _myBubbleColor = Color.FromArgb(155, 232, 99);
            private Color _otherBubbleColor = Color.FromArgb(225, 225, 225);
            private int _cornerRadius = 10;
            private readonly int _padding = 5;
            private readonly int _avatarSpacing = 10;


        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ChatMessage? Message
        {
            get;
            set
            {
                field = value;
                if (value is null)
                {
                    Owner = null;
                }
                else
                {
                    if (value.Type != MessageType.Text) return;
                   
                    Owner = value.Owner;
                    MessageText = value.Content;
                    MessageTime = value.Time;
                    IsMyMessage = value.Owner.IsSelf;
                    
                }
            }
                
        }

        /// <summary>
        /// 消息所有者
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Contact? Owner
            {
                get => _avatar.Owner;
                set => _avatar.Owner = value;
            }

        /// <summary>
        /// 消息文本
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string MessageText
            {
                get => _textBox.Text;
                set
                {
                    _textBox.Text = value;
                    UpdateLayout();
                }
            }

        /// <summary>
        /// 消息时间
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public DateTime MessageTime
        {
            get;
            set
            {
                field = value;
                if (value.Year == DateTime.Now.Year)
                {
                    if (value.Date == DateTime.Today) _timeLabel.Text = value.ToString("HH:mm");
                    else _timeLabel.Text = value.ToString("MM-dd HH:mm");
                }
                else
                {
                    _timeLabel.Text = value.ToString("yyyy-MM-dd HH:mm");
                }
            }
        }

            /// <summary>
            /// 是否是我的消息
            /// </summary>
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsMyMessage
            {
                get => _isMyMessage;
                set
                {
                    _isMyMessage = value;
                    UpdateBubbleStyle();
                }
            }

        /// <summary>
        /// 我的消息气泡颜色
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color MyBubbleColor
            {
                get => _myBubbleColor;
                set
                {
                    _myBubbleColor = value;
                    UpdateBubbleStyle();
                }
            }

        /// <summary>
        /// 他人消息气泡颜色
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color OtherBubbleColor
            {
                get => _otherBubbleColor;
                set
                {
                    _otherBubbleColor = value;
                    UpdateBubbleStyle();
                }
            }

        /// <summary>
        /// 圆角半径
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius
            {
                get => _cornerRadius;
                set
                {
                    _cornerRadius = Math.Max(0, Math.Min(value, 50));
                    UpdateLayout();
                }
            }

        /// <summary>
        /// 最大气泡宽度
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int MaxBubbleWidth
            {
                get => _textBox.MaximumSize.Width;
                set
                {
                    _textBox.MaximumSize = new Size(value, 0);
                    UpdateLayout();
                }
            }
            #endregion

            #region 构造函数
            /// <summary>
            /// 创建文本消息气泡
            /// </summary>
            public TextMessageBubble()
            {
                InitializeComponents();
                CreateContextMenu();
            }


     
            #endregion

            #region 初始化组件
            private void InitializeComponents()
            {
                // 基本设置
                BackColor = Color.Transparent;
                AutoSize = true;
                Padding = new Padding(_padding);

                // 创建头像
                _avatar = new RoundAvatar
                {
                    Size = new Size(40, 40),
                    ShowOnlineStatus = false
                };

                // 创建气泡面板
                _bubblePanel = new Panel
                {
                    BackColor = Color.Transparent,
                    AutoSize = true,
                    Padding = new Padding(12, 8, 12, 8)
                };

            // 创建文本框（支持选择和复制）
            _textBox = new RichTextBox
            {
                //   BackColor = Color.Transparent,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Multiline = true,
                WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.None,
                Font = new Font("Microsoft YaHei", 10f),
                DetectUrls = true,
                ForeColor = Color.Black,
                Location = Point.Empty,
                AutoSize =true,
                    MaximumSize = new Size(300, 0)
            };

                // 创建时间标签
                _timeLabel = new Label
                {
                    AutoSize = true,
                    Font = new Font("Microsoft YaHei", 8f),
                    ForeColor = Color.Gray,
                    BackColor = Color.Transparent
                };

                // 添加控件
                _bubblePanel.Controls.Add(_textBox);
                Controls.Add(_avatar);
                Controls.Add(_bubblePanel);
                Controls.Add(_timeLabel);

                // 绘制气泡
                _bubblePanel.Paint += (sender, e) =>
                {
                    DrawBubble(e.Graphics, _bubblePanel.ClientRectangle);
                };

                // 气泡圆角区域
                SetBubbleRegion();

                // 初始样式
                UpdateBubbleStyle();
            }
            #endregion

            #region 右键菜单
            private void CreateContextMenu()
            {
                var contextMenu = new ContextMenuStrip();

                // 复制菜单项
                var copyItem = new ToolStripMenuItem("复制");
                copyItem.Click += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(_textBox.SelectedText))
                    {
                        Clipboard.SetText(_textBox.SelectedText);
                    }
                    else if (!string.IsNullOrEmpty(_textBox.Text))
                    {
                        Clipboard.SetText(_textBox.Text);
                    }
                };

                // 全选菜单项
                var selectAllItem = new ToolStripMenuItem("全选");
                selectAllItem.Click += (s, e) =>
                {
                    _textBox.SelectAll();
                };

                contextMenu.Items.Add(copyItem);
                contextMenu.Items.Add(new ToolStripSeparator());
                contextMenu.Items.Add(selectAllItem);

                _textBox.ContextMenuStrip = contextMenu;

                // 为气泡面板也添加右键菜单
                _bubblePanel.ContextMenuStrip = contextMenu;
            }
            #endregion

            #region 布局和样式
            /// <summary>
            /// 更新气泡样式
            /// </summary>
            private void UpdateBubbleStyle()
            {
                Color bubbleColor = _isMyMessage ? _myBubbleColor : _otherBubbleColor;
                _bubblePanel.BackColor = bubbleColor;
                _textBox.BackColor = bubbleColor;
                _bubblePanel.Invalidate();
            }

            /// <summary>
            /// 更新布局
            /// </summary>
            public void UpdateLayout()
            {
                if (string.IsNullOrEmpty(_textBox.Text))
                    return;

                // 计算文本大小
                using (Graphics g = CreateGraphics())
                {
                    // 测量文本大小
                    SizeF textSize = g.MeasureString(_textBox.Text.Replace("\v","\r\n"), _textBox.Font, _textBox.MaximumSize.Width);
           
                // 设置文本框大小
                _textBox.Size = new Size(
                        (int)Math.Ceiling(textSize.Width) + 5,
                        (int)Math.Ceiling(textSize.Height) + 15
                    );

                    // 设置气泡面板大小
                    _bubblePanel.Size = new Size(
                        300 + _bubblePanel.Padding.Horizontal,
                        _textBox.Height + _bubblePanel.Padding.Vertical
                    );
                }

                // 设置气泡圆角区域
                SetBubbleRegion();

                // 设置控件位置
                UpdatePositions();

                // 重新绘制
                Invalidate();
            }

            /// <summary>
            /// 更新控件位置
            /// </summary>
            private void UpdatePositions()
            {
                // 头像位置
                _avatar.Location = new Point(Padding.Left, Padding.Top);

                // 气泡位置（始终在头像右侧）
                _bubblePanel.Location = new Point(
                    _avatar.Right + _avatarSpacing,
                    Padding.Top
                );

                // 时间标签位置（气泡右下角）
                _timeLabel.Location = new Point(
                    _bubblePanel.Left + 5,
                    _bubblePanel.Bottom + 2
                );

                // 计算总高度
                Height = Math.Max(_avatar.Bottom, _timeLabel.Bottom) + Padding.Bottom;
            }

            /// <summary>
            /// 设置气泡圆角区域
            /// </summary>
            private void SetBubbleRegion()
            {
                if (_bubbleRegion != null)
                {
                    _bubbleRegion.Dispose();
                }

                using (GraphicsPath path = CreateRoundedRectPath(
                    new Rectangle(0, 0, _bubblePanel.Width, _bubblePanel.Height),
                    _cornerRadius))
                {
                    _bubbleRegion = new Region(path);
                }

                _bubblePanel.Region = _bubbleRegion;
            }
            #endregion

            #region 绘图
            private Region _bubbleRegion;

            /// <summary>
            /// 绘制气泡
            /// </summary>
            private void DrawBubble(Graphics g, Rectangle rect)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color bubbleColor = _isMyMessage ? _myBubbleColor : _otherBubbleColor;

                using (GraphicsPath path = CreateRoundedRectPath(rect, _cornerRadius))
                using (SolidBrush brush = new SolidBrush(bubbleColor))
                {
                    g.FillPath(brush, path);
                }
            }

            /// <summary>
            /// 创建圆角矩形路径
            /// </summary>
            private GraphicsPath CreateRoundedRectPath(Rectangle rect, int radius)
            {
                GraphicsPath path = new GraphicsPath();

                int diameter = radius * 2;
                if (diameter > rect.Width) diameter = rect.Width;
                if (diameter > rect.Height) diameter = rect.Height;

                Rectangle arc = new Rectangle(rect.Location, new Size(diameter, diameter));

                // 左上角
                path.AddArc(arc, 180, 90);

                // 右上角
                arc.X = rect.Right - diameter;
                path.AddArc(arc, 270, 90);

                // 右下角
                arc.Y = rect.Bottom - diameter;
                path.AddArc(arc, 0, 90);

                // 左下角
                arc.X = rect.Left;
                path.AddArc(arc, 90, 90);

                path.CloseFigure();
                return path;
            }
            #endregion

            #region 事件处理
            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                UpdateLayout();
            }

            protected override void OnFontChanged(EventArgs e)
            {
                base.OnFontChanged(e);
                _textBox.Font = Font;
                UpdateLayout();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                UpdatePositions();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _bubbleRegion != null)
                {
                    _bubbleRegion.Dispose();
                }
                base.Dispose(disposing);
            }
            #endregion

          
        }
  
}
