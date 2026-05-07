using FTFWinForm.Models;
using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Media;
using System.Security.Cryptography;
using System.Text;
using System.Timers;
using YSJ.Chat;
using static YSJ.Chat.ChatClient;

namespace FTFWinForm.Controls
{

    /// <summary>
    /// 文件消息气泡控件
    /// </summary>
    public class FileMessageBubble : Panel,IMessageControl
    {
        #region 控件成员
        private RoundAvatar _avatar;
        private Panel _bubblePanel;
        private PictureBox _fileIcon;
        private Label _fileNameLabel;
        private Label _fileSizeLabel;
        private Button _downloadButton;
        private Label _timeLabel;
        private ProgressBar _progressBar;
        #endregion

        #region 属性
        private Color _fileBubbleColor = Color.FromArgb(219, 219, 219);
        private int _cornerRadius = 10;
        private readonly int _padding = 5;
        private readonly int _avatarSpacing = 10;
        private Color _fileNameColor = Color.Black;
        private Color _fileSizeColor = Color.Gray;
        private Color _downloadButtonColor = Color.FromArgb(52, 152, 219);

        /// <summary>
        /// 消息所有者
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Contact? Owner
        {
            get => _avatar.Owner;
            set => _avatar.Owner = value;
        }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        
        public ChatFile ChatFile { get; private set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<ChatFile, Stream, Task>? ProcessNeedFile { get; set; }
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
                    FilePath = string.Empty;

                }
                else
                {
                    if (value.Type != MessageType.File) return;
                    ChatFile chatFile = default;
                    try
                    {
                        chatFile = ChatFile.FromString(value.Content);
                    }
                    catch (Exception) 
                    {
                    
                    }
                    if (chatFile == default) return;
                    Owner = value.Owner;
                    ChatFile = chatFile;
                    FilePath = chatFile.FullName;
                    FileSize = chatFile.Size;
                    MessageTime = value.Time;
                    if (value.Owner.IsSelf)
                    {
                        _downloadButton.Text = "打开";
                    }
                    else
                    {
                        string? path = ChatMessage.GetLocalFilePath(chatFile);
                        if (path is null)
                        {
                            Owner = null;
                            FilePath = string.Empty;
                            return;
                        }
                        if (File.Exists(path))
                        {
                            _downloadButton.Text = "打开";
                        }
                        else
                        {
                            _downloadButton.Text = "下载";
                        }
                    }
                }
            }
        }
        /// <summary>
        /// 文件路径
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string FilePath
        {
            get => _filePath;
            set
            {
                _filePath = value;
                UpdateFileInfo();
            }
        }
        private string _filePath = string.Empty;



        /// <summary>
        /// 文件大小
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public long FileSize
        {
            get => _fileSize;
            set
            {
                _fileSize = value;
                _fileSizeLabel.Text = FormatFileSize(value);
            }
        }
        private long _fileSize = 0;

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
        /// 文件气泡颜色
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color FileBubbleColor
        {
            get => _fileBubbleColor;
            set
            {
                _fileBubbleColor = value;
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
        /// 文件名颜色
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color FileNameColor
        {
            get => _fileNameColor;
            set
            {
                _fileNameColor = value;
                _fileNameLabel.ForeColor = value;
            }
        }

        /// <summary>
        /// 文件大小颜色
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color FileSizeColor
        {
            get => _fileSizeColor;
            set
            {
                _fileSizeColor = value;
                _fileSizeLabel.ForeColor = value;
            }
        }

        /// <summary>
        /// 下载按钮颜色
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color DownloadButtonColor
        {
            get => _downloadButtonColor;
            set
            {
                _downloadButtonColor = value;
                UpdateButtonStyle();
            }
        }
        #endregion

        #region 事件


        /// <summary>
        /// 点击文件气泡时触发
        /// </summary>
        public event EventHandler FileClicked
        {
            add => _bubblePanel.Click += value;
            remove => _bubblePanel.Click -= value;
        }
        #endregion

        #region 构造函数
        /// <summary>
        /// 创建文件消息气泡
        /// </summary>
        public FileMessageBubble()
        {
            InitializeComponents();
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
                BackColor = _fileBubbleColor,
                AutoSize = true,
                Padding = new Padding(12, 12, 12, 12),
                Size = new Size(320, 80),
                Cursor = Cursors.Hand
            };

            // 创建文件图标
            _fileIcon = new PictureBox
            {
                Size = new Size(40, 40),
                Location = new Point(0, 0),
                SizeMode = PictureBoxSizeMode.CenterImage,
                BackColor = Color.Transparent
            };

            // 创建文件名标签
            _fileNameLabel = new Label
            {
                AutoSize = false,
                Size = new Size(180, 20),
                Location = new Point(50, 0),
                Font = new Font("Microsoft YaHei", 9f, FontStyle.Regular),
                ForeColor = _fileNameColor,
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };

            // 创建文件大小标签
            _fileSizeLabel = new Label
            {
                AutoSize = false,
                Size = new Size(180, 20),
                Location = new Point(50, 25),
                Font = new Font("Microsoft YaHei", 8f),
                ForeColor = _fileSizeColor,
                BackColor = Color.Transparent
            };

            // 创建下载按钮
            _downloadButton = new Button
            {
                Text = "下载",
                Size = new Size(60, 30),
                Location = new Point(240, 5),
                Font = new Font("Microsoft YaHei", 9f),
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat
            };
            _progressBar = new()
            {
                Size = new Size(310, 5),
                Location = new(5, 72),
                Maximum = 100,
                Value = 50,
                Visible = false
            };

            // 创建时间标签
            _timeLabel = new Label
            {
                AutoSize = true,
                Font = new Font("Microsoft YaHei", 8f),
                ForeColor = Color.Gray,
                BackColor = Color.Transparent
            };

            // 设置按钮样式
            UpdateButtonStyle();

            // 添加控件到气泡面板
            _bubblePanel.Controls.Add(_fileIcon);
            _bubblePanel.Controls.Add(_fileNameLabel);
            _bubblePanel.Controls.Add(_fileSizeLabel);
            _bubblePanel.Controls.Add(_downloadButton);
            _bubblePanel.Controls.Add(_progressBar);
            // 添加到主面板
            Controls.Add(_avatar);
            Controls.Add(_bubblePanel);
            Controls.Add(_timeLabel);

            // 绘制气泡
            _bubblePanel.Paint += (sender, e) =>
            {
                DrawBubble(e.Graphics, _bubblePanel.ClientRectangle);
            };

            // 创建右键菜单
            ContextMenuStrip contextMenu = new ContextMenuStrip();

            // 添加菜单项
            ToolStripMenuItem item1 = new ToolStripMenuItem("打开所属文件夹");
            item1.Click += (s, e) =>
                {
                    if (Message is null || ChatFile == default) return;
                    try
                    {
                        if (Message.Owner.IsSelf)
                        {
                            string? path = Path.GetDirectoryName(ChatFile.FullName);
                            if (string.IsNullOrEmpty(path)) return;
                            Process.Start("explorer.exe", path);
                        }
                        else
                        {
                            if (string.IsNullOrEmpty(Properties.Settings1.Default.FilePath)) return;
                            Process.Start("explorer.exe", Properties.Settings1.Default.FilePath);
                        }
                    }
                    catch (Exception) { }
                };
            contextMenu.Items.Add(item1);
            _bubblePanel.ContextMenuStrip = contextMenu;


            // 下载按钮点击事件
            _downloadButton.Click += (sender, e) =>
            {
                // 触发下载事件
                OnDownloadClicked(EventArgs.Empty);
            };

            // 更新布局
            UpdateLayout();
        }
        #endregion

        #region 文件信息处理
        /// <summary>
        /// 更新文件信息
        /// </summary>
        private void UpdateFileInfo()
        {
            if (string.IsNullOrEmpty(_filePath))
                return;

            try
            {
                // 获取文件名
                string fileName = Path.GetFileName(_filePath);
                _fileNameLabel.Text = fileName;
                // 设置文件图标
                SetFileIcon(fileName);
            }
            catch (Exception ex)
            {
                _fileNameLabel.Text = "文件信息获取失败";
                _fileSizeLabel.Text = ex.Message;
            }

            UpdateLayout();
        }

        /// <summary>
        /// 设置文件图标
        /// </summary>
        private void SetFileIcon(string fileName)
        {
            try
            {
                string extension = Path.GetExtension(fileName).ToLower();

                // 根据文件扩展名设置不同的图标
                // 这里使用简单的绘图创建图标，你可以替换为实际的图标文件
                _fileIcon.Image = CreateFileIconImage(extension);
            }
            catch
            {
                _fileIcon.Image = CreateDefaultFileIcon();
            }
        }

        /// <summary>
        /// 创建文件图标图片
        /// </summary>
        private Image CreateFileIconImage(string extension)
        {
            Bitmap bitmap = new Bitmap(40, 40);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                // 绘制文件背景
                using (GraphicsPath path = CreateFileIconPath())
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(52, 152, 219)))
                {
                    g.FillPath(brush, path);
                }

                // 绘制文件扩展名
                if (!string.IsNullOrEmpty(extension))
                {
                    string ext = extension.Length > 1 ? extension.Substring(1).ToUpper() : "?";
                    if (ext.Length > 3) ext = ext.Substring(0, 3);

                    using (Font font = new Font("Microsoft YaHei", 8f, FontStyle.Bold))
                    using (SolidBrush brush = new SolidBrush(Color.White))
                    {
                        SizeF textSize = g.MeasureString(ext, font);
                        g.DrawString(ext, font, brush,
                            (bitmap.Width - textSize.Width) / 2,
                            (bitmap.Height - textSize.Height) / 2);
                    }
                }
            }
            return bitmap;
        }

        /// <summary>
        /// 创建文件图标路径
        /// </summary>
        private GraphicsPath CreateFileIconPath()
        {
            GraphicsPath path = new GraphicsPath();

            // 文件主体
            path.AddRectangle(new Rectangle(5, 2, 30, 36));

            // 文件折叠角
            path.AddLine(new Point(35, 2), new Point(35, 12));
            path.AddLine(new Point(25, 12), new Point(25, 2));

            return path;
        }

        /// <summary>
        /// 创建默认文件图标
        /// </summary>
        private Image CreateDefaultFileIcon()
        {
            Bitmap bitmap = new Bitmap(40, 40);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (GraphicsPath path = CreateFileIconPath())
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(150, 150, 150)))
                {
                    g.FillPath(brush, path);
                }
            }
            return bitmap;
        }

        /// <summary>
        /// 格式化文件大小
        /// </summary>
        private string FormatFileSize(long bytes)
        {
            if (bytes <= 0) return "0 B";

            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            int order = 0;
            double len = bytes;

            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len /= 1024;
            }

            return $"{len:0.##} {sizes[order]}";
        }
        #endregion

        #region 布局和样式
        /// <summary>
        /// 更新气泡样式
        /// </summary>
        private void UpdateBubbleStyle()
        {
            _bubblePanel.BackColor = _fileBubbleColor;
            _fileIcon.BackColor = _fileBubbleColor;
            _fileNameLabel.BackColor = _fileBubbleColor;
            _fileSizeLabel.BackColor = _fileBubbleColor;
            _bubblePanel.Invalidate();
        }

        /// <summary>
        /// 更新按钮样式
        /// </summary>
        private void UpdateButtonStyle()
        {
            _downloadButton.BackColor = _downloadButtonColor;
            _downloadButton.ForeColor = Color.White;
            _downloadButton.FlatAppearance.BorderSize = 0;

        }

        /// <summary>
        /// 更新布局
        /// </summary>
        public void UpdateLayout()
        {
            // 确保文件名标签不超出边界
            int maxFileNameWidth = 180;
            if (_fileNameLabel.Width > maxFileNameWidth)
            {
                _fileNameLabel.Width = maxFileNameWidth;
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

            using (GraphicsPath path = CreateRoundedRectPath(rect, _cornerRadius))
            using (SolidBrush brush = new SolidBrush(_fileBubbleColor))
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


        /// <summary>
        /// 触发下载点击事件
        /// </summary>
        protected virtual async void OnDownloadClicked(EventArgs e)
        {
            var ChatFile = this.ChatFile;
            if (Message is null || Owner is null || ChatFile == default) return;
            if (_downloadButton.Text == "打开")
            {
                if (Message.Owner.IsSelf)
                {

                    try
                    {
                        if (!File.Exists(ChatFile.FullName) || new FileInfo(ChatFile.FullName).Length != ChatFile.Size)
                        {
                            SystemSounds.Exclamation.Play();
                            return;
                        }
                        using (var stream = File.Open(ChatFile.FullName, FileMode.Open))
                        {
                            _downloadButton.Enabled = false;
                            byte[] hash = await SHA256.HashDataAsync(stream);
                            if (!hash.SequenceEqual(ChatFile.SHA256))
                            {
                                SystemSounds.Exclamation.Play();
                                return;
                            }
                        }
                        // 使用默认程序打开文件
                        Process.Start(new ProcessStartInfo { FileName = ChatFile.FullName, UseShellExecute = true });
                    }
                    catch (Exception ee) { MessageBox.Show($"文件打开失败，详情：{ee.Message}"); }
                    finally
                    {
                        _downloadButton.Enabled = true;
                    }
                }
                else
                {
                    string? fullname = ChatMessage.GetLocalFilePath(ChatFile);
                    if (!File.Exists(fullname))
                    {
                        _downloadButton.Text = "下载";
                        return;
                    }
                    if (new FileInfo(fullname).Length != ChatFile.Size)
                    {
                        MessageBox.Show("警告：存在同名文件，但文件长度比对不一致");
                        return;
                    }
                    try
                    {
                        using (var stream = File.Open(fullname, FileMode.Open))
                        {
                            var hash = await SHA256.HashDataAsync(stream);
                            if (!hash.SequenceEqual(ChatFile.SHA256))
                            {
                                MessageBox.Show("警告：存在同名文件，但哈希比对不一致");
                                return;
                            }
                        }


                        // 使用默认程序打开文件
                        Process.Start(new ProcessStartInfo { FileName = ChatMessage.GetLocalFilePath(ChatFile), UseShellExecute = true });
                    }
                    catch (Exception) { SystemSounds.Exclamation.Play(); }
                    return;
                }
            }
            else if (_downloadButton.Text == "下载")
            {
               
                if (Message.Owner.IsSelf||ProcessNeedFile is null) return;
                string? path = ChatMessage.GetLocalFilePath(ChatFile);
                if (path is null) return;
                if (File.Exists(path))
                {
                    _downloadButton.Text = "打开";
                    return;
                }
                System.Threading.Timer? timer = null;
                 var temName = ChatMessage.GetLocalFilePath(Base64Url.EncodeToString(ChatFile.SHA256) + "." + "ftfdownloading");
                long position = 0;
                FileMode fileMode = FileMode.CreateNew;
                try
                {

                    if (File.Exists(temName))
                    {
                        var teminfo = new FileInfo(temName);
                        if (teminfo.Length > ChatFile.Size)
                        {

                            File.Delete(temName);

                        }
                        else if (teminfo.Length == ChatFile.Size)
                        {
                            using var files = File.Open(temName, FileMode.Open);
                            if ((await SHA256.HashDataAsync(files)).SequenceEqual(ChatFile.SHA256))
                            {
                                files.Dispose();
                                File.Move(temName, path);
                                _downloadButton.Text = "打开";
                                return;
                            }
                            else
                            {
                                files.Dispose();
                                File.Delete(temName);
                            }
                        }
                        else
                        {
                            position = teminfo.Length;
                            fileMode = FileMode.Open;
                        }
                    }

                    if (temName is null)
                    {
                        throw new Exception("找不到文件下载目录，请先配置文件下载目录");
                    }
                    using (var stream = File.Open(temName,fileMode))
                    {
                      
                        stream.Position = position;
                        _progressBar.Value = 0;
                        timer = new(_ =>
                       {
                           this.Invoke(() =>
                           {
                               try
                               {
                                   _progressBar.Value = (int)((stream.Position / (double)ChatFile.Size) * 100);
                               }
                               catch (Exception) { timer?.Dispose(); }
                           });
                       }, null, 0, 1000);
                        _progressBar.Visible = true;

                        _downloadButton.Enabled = false;
                      
                            await ProcessNeedFile.Invoke(ChatFile with { CurrentSize = position }, stream);
                            await stream.FlushAsync();
                     
                    }
                    File.Move(temName, path);
                }
                catch (Exception)
                {
                    _downloadButton.Text = "下载";
                    return;
                }
                finally
                {

                    _downloadButton.Enabled = true;
                  
                    _progressBar.Visible = false;
                    timer?.Dispose();
                }
              
                _downloadButton.Text = "打开";
                return;
            }
           
            
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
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

        #region 公共方法
        /// <summary>
        /// 设置自定义文件图标
        /// </summary>
        public void SetCustomFileIcon(Image icon)
        {
            if (icon != null)
            {
                _fileIcon.Image = icon;
            }
        }

        /// <summary>
        /// 设置自定义下载按钮文本
        /// </summary>
        public void SetDownloadButtonText(string text)
        {
            _downloadButton.Text = text;
        }

        /// <summary>
        /// 启用或禁用下载按钮
        /// </summary>
        public void SetDownloadEnabled(bool enabled)
        {
            _downloadButton.Enabled = enabled;
        }
        #endregion

        #region 静态方法
        /// <summary>
        /// 快速创建文件消息气泡
        /// </summary>
        public static FileMessageBubble Create(ChatMessage message)
        {
            return new FileMessageBubble() { Message = message };
        }


        #endregion
    }

}
