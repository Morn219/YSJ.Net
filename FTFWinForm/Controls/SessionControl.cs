using FTFWinForm.Controller;
using FTFWinForm.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Primitives;
using SQLitePCL;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration.Internal;
using System.Data;
using System.Drawing;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using System.Windows.Forms;
using YSJ.Chat;
using YSJ.Net.P2P;
using static System.Windows.Forms.Control;

namespace FTFWinForm.Controls
{
    public partial class SessionControl : UserControl
    {
        public SessionControl(int sessionId)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            var model = Context.Sessions.Find(sessionId);

            ArgumentNullException.ThrowIfNull(model, nameof(sessionId));
            Context.Entry(model).Collection(s => s.Contacts).Load();
            Model = model;
            SelfContact = Context.Contacts.First();
            var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(SelfContact.PublicKey);
            Self = ecdsa;
        }
        /// <summary>
        /// 需要include(x=>x.Contacts)
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Session Model { get; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public FTFDbContext Context { get; } = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Contact SelfContact { get; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SessionClient<ChatClientController> Client { get; } = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ECDsa Self { get; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public required LinkerController Linker { get; init; }

        public event Action<Contact>? ContactUpdated;

        volatile int _linkCount;

        readonly Channel<ChatMessage> _channel_addMessages = Channel.CreateUnbounded<ChatMessage>();
        readonly CancellationTokenSource _tokenSource = new();
        //数据库中最后一条消息的ID
        long _messageIndex;
        long _upLine, _downLine;
        const int SCALE = 20;
        const int MAXCOUNT = 200;

        private readonly SemaphoreSlim _message_lock = new(1, 1);

        Control CreateMessageControl(ChatMessage message)
        {
            if (message.Type == MessageType.Text) return new TextMessageBubble() { Message = message };
            else
            {
                return new FileMessageBubble()
                {
                    Message = message,
                    ProcessNeedFile = (x, y) =>
                    {
                        if (Client.IsContain(message.Owner.Id))
                        {
                            return Client.NeedFileAsync(message.Owner.Id, x, y);
                        }
                        else return Task.FromException(new Exception("对方离线"));
                    }
                };
                ;
            }
        }

        //添加新的消息
        private async Task AddMessageAsync(ChatMessage message)
        {
            await _message_lock.WaitAsync();
            this.Invoke(() =>
            {

                try
                {
                    Model.Messages.Add(message);
                    if (_downLine != _messageIndex + Model.Messages.Count - 1)
                    {
                        button3.ForeColor = Color.Green;
                        return;
                    }
                    button3.ForeColor = Color.Black;
                    _downLine++;
                    if (flowLayoutPanel1.Controls.Count >= MAXCOUNT)
                    {
                        flowLayoutPanel1.SuspendLayout();
                        for (int i = 0; i < MAXCOUNT / 2; i++) flowLayoutPanel1.Controls.RemoveAt(0);
                        flowLayoutPanel1.ResumeLayout();
                        _upLine += (MAXCOUNT / 2);
                    }
                    flowLayoutPanel1.Controls.Add(CreateMessageControl(message));
                    flowLayoutPanel1.ScrollControlIntoView(flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - 1]);
                }
                finally
                {
                    _message_lock.Release();
                }
            });


        }

        public async void AddMessage(ChatMessage message)
        {
            await _channel_addMessages.Writer.WriteAsync(message);
        }
        //消息往上滑
        public async Task Message_Up()
        {
            await _message_lock.WaitAsync();
            try
            {
                flowLayoutPanel1.SuspendLayout();
                long count = _upLine - _messageIndex;
                if (count > 0)
                {
                    if (count >= SCALE)
                    {
                        var a = flowLayoutPanel1.Controls.Count + SCALE - MAXCOUNT;
                        if (a > 0)
                        {

                            Control[] controls = new Control[MAXCOUNT / 2 + SCALE];
                            for (int i = 0; i < MAXCOUNT / 2; i++)
                            {
                                controls[SCALE + i] = flowLayoutPanel1.Controls[i];
                            }
                            var anchor = count - SCALE;
                            for (int ii = 0; ii < SCALE; ii++)
                            {
                                var message = Model.Messages[(int)(anchor + ii)];
                                controls[ii] = CreateMessageControl(message);
                            }

                            _upLine -= SCALE;
                            _downLine -= (flowLayoutPanel1.Controls.Count - MAXCOUNT / 2);
                            flowLayoutPanel1.Controls.Clear();
                            flowLayoutPanel1.Controls.AddRange(controls);

                        }
                        else
                        {
                            Control[] controls = new Control[flowLayoutPanel1.Controls.Count + SCALE];
                            flowLayoutPanel1.Controls.CopyTo(controls, SCALE);
                            var anchor = count - SCALE;
                            for (int ii = 0; ii < SCALE; ii++)
                            {
                                var message = Model.Messages[(int)(anchor + ii)];
                                controls[ii] = CreateMessageControl(message);
                            }
                            _upLine -= SCALE;
                            flowLayoutPanel1.Controls.Clear();
                            flowLayoutPanel1.Controls.AddRange(controls);

                        }
                    }
                    else
                    {
                        var a = flowLayoutPanel1.Controls.Count + SCALE - MAXCOUNT;
                        if (a > 0)
                        {
                            Control[] controls = new Control[MAXCOUNT / 2 + SCALE];
                            for (int i = 0; i < MAXCOUNT / 2; i++)
                            {
                                controls[SCALE + i] = flowLayoutPanel1.Controls[i];
                            }
                            for (int ii = 0; ii < count; ii++)
                            {
                                controls[SCALE - count + ii] = CreateMessageControl(Model.Messages[ii]);
                            }
                            int index = 0;
                            foreach (var i in (await Context.Entry(Model).Collection(m => m.Messages).Query().OrderBy(m => m.Id).AsNoTracking().TakeLast((int)(SCALE - count)).Select(m => new { m, m.Owner.Id }).ToListAsync()).OrderByDescending(m => m.m.Id))
                            {
                                i.m.Owner = await Context.Contacts.FindAsync(i.Id);
                                controls[SCALE - count - (++index)] = CreateMessageControl(i.m);

                            }
                            _upLine -= (SCALE - count + index);
                            _downLine -= (flowLayoutPanel1.Controls.Count - MAXCOUNT / 2);
                            flowLayoutPanel1.Controls.Clear();
                            if (SCALE - count - index == 0) flowLayoutPanel1.Controls.AddRange(controls);
                            else flowLayoutPanel1.Controls.AddRange(controls[(int)(SCALE - count - index)..]);


                        }
                        else
                        {
                            Control[] controls = new Control[flowLayoutPanel1.Controls.Count + SCALE];
                            flowLayoutPanel1.Controls.CopyTo(controls, SCALE);

                            int index = 0;
                            foreach (var i in (await Context.Entry(Model).Collection(m => m.Messages).Query().OrderBy(m => m.Id).AsNoTracking().TakeLast((int)(SCALE - count)).Select(m => new { m, m.Owner.Id }).ToListAsync()).OrderByDescending(m => m.m.Id))
                            {
                                i.m.Owner = await Context.Contacts.FindAsync(i.Id);
                                controls[SCALE - count - (++index)] = CreateMessageControl(i.m);

                            }
                            _upLine -= (SCALE - count + index);
                            flowLayoutPanel1.Controls.Clear();
                            if (SCALE - count - index == 0) flowLayoutPanel1.Controls.AddRange(controls);
                            else flowLayoutPanel1.Controls.AddRange(controls[(int)(SCALE - count - index)..]);
                        }
                    }
                }
                else
                {
                    if (flowLayoutPanel1.Controls.Count + SCALE > MAXCOUNT)
                    {
                        Control[] controls = new Control[MAXCOUNT / 2 + SCALE];


                        var query = await Context.Entry(Model).Collection(s => s.Messages).Query().AsNoTracking().OrderByDescending(i => i.Id).Where(i => i.Id < ((IMessageControl)flowLayoutPanel1.Controls[0]).Message!.Id).Take(SCALE).Select(m => new { m, m.Owner.Id }).ToListAsync();
                        int index = 0;
                        foreach (var i in query)
                        {
                            i.m.Owner = await Context.Contacts.FindAsync(i.Id);
                            controls[SCALE - (++index)] = CreateMessageControl(i.m);
                        }
                        if (index == 0)
                        {

                            return;
                        }

                        for (int i = 0; i < MAXCOUNT / 2; i++)
                        {
                            controls[SCALE + i] = flowLayoutPanel1.Controls[i];
                        }
                        _upLine -= index;
                        _downLine -= (flowLayoutPanel1.Controls.Count - MAXCOUNT / 2);
                        flowLayoutPanel1.Controls.Clear();
                        if (SCALE == index) flowLayoutPanel1.Controls.AddRange(controls);
                        else flowLayoutPanel1.Controls.AddRange(controls[(SCALE - index)..]);
                    }
                    else
                    {
                        Control[] controls = new Control[flowLayoutPanel1.Controls.Count + SCALE];

                        var query = await Context.Entry(Model).Collection(s => s.Messages).Query().AsNoTracking().OrderByDescending(i => i.Id).Where(i => i.Id < ((IMessageControl)flowLayoutPanel1.Controls[0]).Message!.Id).Take(SCALE).Select(m => new { m, m.Owner.Id }).ToListAsync();
                        int index = 0;

                        foreach (var i in query)
                        {
                            i.m.Owner = await Context.Contacts.FindAsync(i.Id);
                            controls[SCALE - (++index)] = CreateMessageControl(i.m);

                        }
                        if (index == 0)
                        {

                            return;
                        }
                        flowLayoutPanel1.Controls.CopyTo(controls, SCALE);
                        _upLine -= (index);
                        flowLayoutPanel1.Controls.Clear();
                        if (index == SCALE) flowLayoutPanel1.Controls.AddRange(controls);
                        else flowLayoutPanel1.Controls.AddRange(controls[(SCALE - index)..]);
                    }
                }
                flowLayoutPanel1.ResumeLayout();
            }
            finally
            {
                _message_lock.Release();
            }
        }
        //消息往下滑
        public async Task Message_Down()
        {
            await _message_lock.WaitAsync();
            flowLayoutPanel1.SuspendLayout();
            try
            {

                if (_downLine >= _messageIndex)
                {
                    if (_downLine - _messageIndex == Model.Messages.Count)
                    {
                        this.Invoke(() =>
                        {
                            button3.ForeColor = Color.Black;
                        });
                        return;
                    }

                    if (flowLayoutPanel1.Controls.Count + SCALE > MAXCOUNT)
                    {
                        Control[] controls = new Control[MAXCOUNT / 2 + SCALE];
                        for (int i = 0; i < MAXCOUNT / 2; i++)
                        {
                            controls[i] = flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - MAXCOUNT / 2 + i];
                        }
                        int index = 0;
                        int a = (int)(_downLine - _messageIndex);
                        while (index < SCALE)
                        {
                            if ((Model.Messages.Count - a - index) <= 0) break;
                            controls[MAXCOUNT / 2 + index++] = CreateMessageControl(Model.Messages[a + index]);
                        }
                        _upLine += (flowLayoutPanel1.Controls.Count - MAXCOUNT / 2);
                        _downLine += (index);
                        flowLayoutPanel1.Controls.Clear();
                        if (index == SCALE) flowLayoutPanel1.Controls.AddRange(controls);
                        else flowLayoutPanel1.Controls.AddRange(controls[..(MAXCOUNT / 2 + index)]);
                        return;

                    }
                    else
                    {
                        Control[] controls = new Control[SCALE];


                        int index = 0;
                        int a = (int)(_downLine - _messageIndex);
                        while (index < SCALE)
                        {
                            if ((Model.Messages.Count - a - index) == 0)
                            {
                                break;
                            }
                            else controls[index++] = CreateMessageControl(Model.Messages[a + index]);
                        }

                        _downLine += (index);

                        if (index == SCALE) flowLayoutPanel1.Controls.AddRange(controls);
                        else flowLayoutPanel1.Controls.AddRange(controls[..(index)]);
                        return;
                    }
                }
                else
                {
                    int count = (int)(_messageIndex - _downLine);
                    var query = Context.Entry(Model).Collection(s => s.Messages).Query().AsNoTracking().Where(m => m.Id > ((IMessageControl)flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - 1]).Message!.Id).Take(SCALE).Select(m => new { m, m.Owner.Id });

                    if (count >= SCALE)
                    {

                        if (flowLayoutPanel1.Controls.Count + SCALE > MAXCOUNT)
                        {
                            Control[] controls = new Control[MAXCOUNT / 2 + SCALE];

                            for (int i = 0; i < MAXCOUNT / 2; i++) controls[i] = flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - MAXCOUNT / 2 + i];
                            int tem_count = 0;
                            await foreach (var ii in query.AsAsyncEnumerable())
                            {
                                ii.m.Owner = await Context.Contacts.FirstOrDefaultAsync(c => c.Id == ii.Id);
                                controls[MAXCOUNT / 2 + (tem_count++)] = CreateMessageControl(ii.m);
                            }
                            _upLine += (flowLayoutPanel1.Controls.Count - MAXCOUNT / 2);
                            _downLine += (tem_count < SCALE ? count : SCALE);
                            flowLayoutPanel1.Controls.Clear();

                            flowLayoutPanel1.Controls.AddRange(tem_count == SCALE ? controls : controls[..(MAXCOUNT / 2 + tem_count)]);
                            return;
                        }
                        else
                        {
                            int i = 0;
                            await foreach (var ii in query.AsAsyncEnumerable())
                            {
                                ii.m.Owner = await Context.Contacts.FirstOrDefaultAsync(c => c.Id == ii.Id);
                                flowLayoutPanel1.Controls.Add(CreateMessageControl(ii.m));
                                i++;
                            }

                            _downLine += i < SCALE ? count : i;
                            return;
                        }


                    }
                    else
                    {
                        if (flowLayoutPanel1.Controls.Count + SCALE > MAXCOUNT)
                        {
                            Control[] controls = new Control[MAXCOUNT / 2 + SCALE];

                            for (int i = 0; i < MAXCOUNT / 2; i++) controls[i] = flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - MAXCOUNT / 2 + i];
                            int tem_count = 0;
                            await foreach (var ii in query.AsAsyncEnumerable())
                            {
                                ii.m.Owner = await Context.Contacts.FirstOrDefaultAsync(c => c.Id == ii.Id);
                                controls[MAXCOUNT / 2 + (tem_count++)] = CreateMessageControl(ii.m);
                            }
                            _upLine += (flowLayoutPanel1.Controls.Count - MAXCOUNT / 2);
                            if (tem_count < SCALE)
                            {

                                int a_count = 0;
                                foreach (var i in Model.Messages)
                                {
                                    controls[tem_count++] = CreateMessageControl(i);
                                    a_count++;
                                    if (tem_count == SCALE) break;
                                }
                                _downLine = _messageIndex + a_count;
                                flowLayoutPanel1.Controls.Clear();
                                flowLayoutPanel1.Controls.AddRange(tem_count == SCALE ? controls : controls[..(MAXCOUNT / 2 + tem_count)]);
                                return;
                            }
                            else
                            {

                                _downLine += tem_count;
                                flowLayoutPanel1.Controls.Clear();
                                flowLayoutPanel1.Controls.AddRange(controls);
                                return;
                            }
                        }
                        else
                        {
                            int tem_count = 0;
                            await foreach (var ii in query.AsAsyncEnumerable())
                            {
                                ii.m.Owner = await Context.Contacts.FirstOrDefaultAsync(c => c.Id == ii.Id);
                                flowLayoutPanel1.Controls.Add(CreateMessageControl(ii.m));
                                tem_count++;
                            }

                            if (tem_count < SCALE)
                            {

                                int a_count = 0;
                                foreach (var i in Model.Messages)
                                {
                                    flowLayoutPanel1.Controls.Add(CreateMessageControl(i));
                                    a_count++;
                                    if (tem_count + a_count == SCALE) break;
                                }
                                _downLine = _messageIndex + a_count;
                                return;
                            }
                            else
                            {

                                _downLine += tem_count;
                                return;
                            }
                        }

                    }

                }
            }
            finally
            {
                flowLayoutPanel1.ResumeLayout();
                _message_lock.Release();
            }
        }
        //跳转
        public async Task Message_Skip(DateTime time)
        {
            await _message_lock.WaitAsync();
            flowLayoutPanel1.SuspendLayout();
            try
            {
                if (flowLayoutPanel1.Controls.Count != 0)
                {
                    var startTime = ((IMessageControl)flowLayoutPanel1.Controls[0]).Message!.Time;
                    var endTime = ((IMessageControl)flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - 1]).Message!.Time;
                    if (time >= startTime && time <= endTime)
                    {
                        foreach (Control i in flowLayoutPanel1.Controls)
                        {
                            if (time <= ((IMessageControl)i).Message!.Time)
                            {
                                flowLayoutPanel1.ScrollControlIntoView(i);

                            }
                        }
                        return;
                    }
                }
                if (Model.Messages.Count > 0 && time > Model.Messages[^1].Time)
                {
                    MessageBox.Show($"暂无 {time} 之后的下消息");
                    return;
                }
                flowLayoutPanel1.Controls.Clear();


                if (Model.Messages.Count == 0 || time < Model.Messages[0].Time)
                {
                    var query = Context.Entry(Model).Collection(s => s.Messages).Query().AsNoTracking().Where(m => m.Time >= time).Take(MAXCOUNT / 2).Select(m => new { m, m.Owner.Id });
                    await foreach (var i in query.AsAsyncEnumerable())
                    {
                        i.m.Owner = await Context.Contacts.FindAsync(i.Id);
                        flowLayoutPanel1.Controls.Add(CreateMessageControl(i.m));
                        if (flowLayoutPanel1.Controls.Count == MAXCOUNT / 2)
                        {
                            _upLine = ((IMessageControl)flowLayoutPanel1.Controls[0]).Message!.Id;
                            _downLine = i.m.Id;
                            flowLayoutPanel1.ScrollControlIntoView(flowLayoutPanel1.Controls[0]);
                            return;
                        }
                    }

                }


                int index = 0;
                for (int i = 0; i < Model.Messages.Count; i++)
                {
                    if (Model.Messages[i].Time >= time)
                    {
                        index = i;
                        break;
                    }
                }
                for (; index < Model.Messages.Count; index++)
                {
                    flowLayoutPanel1.Controls.Add(CreateMessageControl(Model.Messages[index]));
                    if (flowLayoutPanel1.Controls.Count >= MAXCOUNT / 2)
                    {
                        index++;
                        break;
                    }
                }
                _downLine = _messageIndex + index;
                _upLine = _downLine - flowLayoutPanel1.Controls.Count;
                if (flowLayoutPanel1.Controls.Count > 0) flowLayoutPanel1.ScrollControlIntoView(flowLayoutPanel1.Controls[0]);
                return;


            }
            finally
            {
                flowLayoutPanel1.ResumeLayout();
                _message_lock.Release();

            }
        }

        //回到最底部
        public async Task Message_ToDown()
        {
            await _message_lock.WaitAsync();
            flowLayoutPanel1.SuspendLayout();
            try
            {
                if (flowLayoutPanel1.Controls.Count == 0) return;
                if (Model.Messages.Count == 0)
                {
                    flowLayoutPanel1.ScrollControlIntoView(flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - 1]);
                    return;
                }
                if (((IMessageControl)flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - 1]).Message == Model.Messages[^1])
                {
                    flowLayoutPanel1.ScrollControlIntoView(flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - 1]);
                    return;
                }
                flowLayoutPanel1.Controls.Clear();
                if (Model.Messages.Count > 0)
                {

                    if (Model.Messages.Count < MAXCOUNT / 2)
                    {

                        foreach (var i in Model.Messages)
                        {
                            flowLayoutPanel1.Controls.Add(CreateMessageControl(i));
                        }
                        _upLine = _messageIndex;
                        _downLine = _upLine + Model.Messages.Count;

                    }
                    else
                    {
                        for (int i = 0; i < MAXCOUNT / 2; i++)
                        {
                            flowLayoutPanel1.Controls.Add(CreateMessageControl(Model.Messages[^(MAXCOUNT / 2 - i)]));
                        }
                        _upLine = _messageIndex + (Model.Messages.Count - MAXCOUNT / 2);
                        _downLine = _messageIndex + Model.Messages.Count;
                    }

                    flowLayoutPanel1.ScrollControlIntoView(flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - 1]);
                    return;
                }
                else
                {
                    int count = 0;
                    await foreach (var i in Context.Entry(Model).Collection(s => s.Messages).Query().OrderBy(m => m.Id).AsNoTracking().TakeLast(MAXCOUNT / 2).Select(m => new { m, m.Owner.Id }).ToAsyncEnumerable())
                    {
                        i.m.Owner = await Context.Contacts.FindAsync(i.Id);
                        flowLayoutPanel1.Controls.Add(CreateMessageControl(i.m));
                        count++;
                    }
                    if (count == 0)
                    {
                        _upLine = _messageIndex;
                        _downLine = _messageIndex;
                        return;

                    }
                    else
                    {
                        _upLine = _messageIndex - count;
                        _downLine = _messageIndex;
                        flowLayoutPanel1.ScrollControlIntoView(flowLayoutPanel1.Controls[flowLayoutPanel1.Controls.Count - 1]);
                        return;
                    }
                }
            }
            finally
            {
                flowLayoutPanel1.ResumeLayout();
                _message_lock.Release();
            }
        }


        public async Task InitAsync()
        {

            _messageIndex = await Context.Entry(Model).Collection(m => m.Messages).Query().AsNoTracking().OrderBy(m => m.Id).Select(m => m.Id).LastOrDefaultAsync();
            _upLine = _messageIndex;
            _downLine = _messageIndex;
            Client.Init();

            StartAddMessage();
            async void StartAddMessage()
            {
                while (true)
                {
                    try
                    {

                        await AddMessageAsync(await _channel_addMessages.Reader.ReadAsync(_tokenSource.Token));
                    }
                    catch (Exception) { return; }
                }
            }
            Client.RemoteIdentityUpdated += (x, y) =>
            {
                x.Remote.FromBytes(y);
                Model.Name = x.Remote.Name;
                ContactUpdated?.Invoke(x.Remote);
            };
            Client.ReceiveMessaged += (x, y) =>
            {
                this.Invoke(() =>
                {
                    AddMessage(new ChatMessage() { Owner = x.Remote, Type = MessageType.Text, Content = y, Time = DateTime.Now });
                });
            };
            Client.ReceiveFiled += (x, y) =>
            {
                this.Invoke(() =>
                {
                    AddMessage(new ChatMessage() { Owner = x.Remote, Type = MessageType.File, Content = y.ToString(), Time = DateTime.Now });
                });
            };

            Client.NeedFiled += async (x, y) =>
            {
                if (!Model.Contacts.Any(c => c.Id == x.Remote.Id)) return null;
                string temstring = y.ToString();
                if (!Model.Messages.Any(x => x.Owner.IsSelf && x.Content == temstring))
                {
                    await _message_lock.WaitAsync();

                    var state = Context.Entry(Model).Collection(m => m.Messages).Query().Any(message => message.Owner == SelfContact && message.Content == temstring);
                    _message_lock.Release();
                    if (!state) return null;
                }

                var path = y.FullName;
                if (string.IsNullOrEmpty(path)) return null;
                FileStream? stream = null;
                try
                {
                    stream = File.Open(path, FileMode.Open);
                    if (!(await SHA256.HashDataAsync(stream)).SequenceEqual(y.SHA256))
                    {
                        stream.Dispose();
                        return null;
                    }
                }
                catch (Exception )
                {
                    stream?.Dispose();
                    return null;
                }
                stream.Position = y.CurrentSize;
                this.Invoke(() => label_filetip.Text = $"对方正在从你的设备中下载文件：{y.FullName}");
                System.Threading.Timer? timer = null;
                timer = new(_ =>
                {
                 
                    if (stream.SafeFileHandle.IsClosed)
                    {
                        this.Invoke(() => label_filetip.Text = string.Empty);
                        timer?.Dispose();
                    }
                }, null, 0, 1500);
                return stream;
            };
            foreach (var i in Model.Contacts)
            {
                var contact = i;
                var ecdsa = ECDsa.Create();
                ecdsa.ImportFromPem(contact.PublicKey);

                _ = Task.Run(() =>
                {
                    ContactStartLan();
                    ContactStart();
                });
                async void ContactStartLan()
                {

                    while (true)
                    {
                        ChatClientController other;
                        try
                        {
                            var s = await Linker.LinkAsync(ecdsa, LinkerController.LinkerType.Lan, _tokenSource.Token);
                            other = new(new P2PSocket(s), contact);
                            await other.InitAsync(Self, ecdsa);
                            Interlocked.Increment(ref _linkCount);
                            this.Invoke(() =>
                            {

                                label1.ForeColor = Color.Green;

                            });
                            Client.AddClient(contact.Id, other, (int)LinkerController.LinkerType.Lan);
                            other.Closed += () =>
                            {
                                Interlocked.Decrement(ref _linkCount);
                                this.Invoke(() =>
                                {
                                    if (_linkCount <= 0) label1.ForeColor = Color.Red;

                                });
                                ContactStartLan();
                            };
                            other.SelfIdentity = SelfContact.ToBytes();
                            return;
                        }
                        catch (Exception e)
                        {
                            if (Linker.IsDispoed || !Model.Contacts.Contains(contact) || _tokenSource.IsCancellationRequested) return;
                            continue;
                        }

                    }
                }

                async void ContactStart()
                {
                    ChatClientController? other=null;

                    while (true)
                    {
                        try
                        {
                            var s = await Linker.LinkAsync(ecdsa, LinkerController.LinkerType.Public, _tokenSource.Token);

                            other = new(new P2PSocket(s), contact);
                            await other.InitAsync(Self, ecdsa);
                            other.SelfIdentity = SelfContact.ToBytes();
                            break;
                        }
                        catch (Exception)
                        {
                            other?.Dispose();
                            other = null;
                            if (Linker.IsDispoed || !Model.Contacts.Contains(contact) || _tokenSource.IsCancellationRequested) return;
                            await Task.Delay(1000 * 8);
                            continue;
                        }
                    }



                    Interlocked.Increment(ref _linkCount);
                    this.Invoke(() =>
                    {
                        if (label1.ForeColor != Color.Green) label1.ForeColor = Color.Blue;
                    });
                    Client.AddClient(contact.Id, other, (int)LinkerController.LinkerType.Public);
                    other.Closed += () =>
                    {

                        Interlocked.Decrement(ref _linkCount);
                        this.Invoke(() =>
                        {
                            if (_linkCount <= 0) label1.ForeColor = Color.Red;

                        });
                        ContactStart();
                    };
                    return;
                }
            }


        }

        public void UpdateSelf(Contact self)
        {
            SelfContact.Name = self.Name;
            SelfContact.Status = self.Status;
            SelfContact.Avatar = self.Avatar;

            Client.SelfIdentity = self.ToBytes();
        }

        //发送文件
        private async void button2_Click(object sender, EventArgs e)
        {
            button2.Enabled = false;
            byte[]? hash = null;
            try
            {
                if (openFileDialog1.ShowDialog() != DialogResult.OK || string.IsNullOrEmpty(openFileDialog1.FileName)) return;

                using var stream = File.Open(openFileDialog1.FileName, FileMode.Open);

                hash = await SHA256.HashDataAsync(stream);
            }
            catch (Exception ee)
            {
                MessageBox.Show($"文件发送失败，详情：{ee.Message}");
            }
            finally
            {
                button2.Enabled = true;
            }
            if (hash is not null)
            {
                var message = new ChatClient.ChatFile() { SHA256 = hash, Size = new FileInfo(openFileDialog1.FileName).Length, FullName = openFileDialog1.FileName };
                await Client.SendFileAsync(message);
                AddMessage(new ChatMessage() { Owner = SelfContact, Content = message.ToString(), Type = MessageType.File, Time = DateTime.Now });
            }


        }
        bool _flag_scroll;
        private async void flowLayoutPanel1_Scroll(object sender, ScrollEventArgs e)
        {
            if (_flag_scroll) return;
            _flag_scroll = true;
            if (e.NewValue == 0)
            {
                await Message_Up();
            }
            else if (e.NewValue >= flowLayoutPanel1.VerticalScroll.Maximum - flowLayoutPanel1.ClientSize.Height - 5)
            {
                await Message_Down();
            }
            _flag_scroll = false;
        }

        private async void button4_Click(object sender, EventArgs e)
        {
            var date = HistoryMessageForm.ShowShareDialog();
            if (date is null) return;
            button4.Enabled = false;
            await Message_Skip(date.Value);
            button4.Enabled = true;
        }

        //===========发送文字消息
        private async void button1_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(richTextBox1.Text)) return;

            await Client.SendChatMessageAsync(richTextBox1.Text);
            AddMessage(new ChatMessage() { Owner = SelfContact, Content = richTextBox1.Text, Type = MessageType.Text, Time = DateTime.Now });
            richTextBox1.Text = string.Empty;
        }

        private void label1_ForeColorChanged(object sender, EventArgs e)
        {
            if (label1.ForeColor == Color.Red)
            {
                button1.Enabled = false;
                button2.Enabled = false;
            }
            else
            {
                button1.Enabled = true;
                button2.Enabled = true;
            }
        }

        private void label1_Click(object sender, EventArgs e)
        {

        }

        public async Task CloseAsync()
        {
            await Context.SaveChangesAsync();
            await Context.DisposeAsync();
            _tokenSource.Cancel();
            await Client.DisposeAsync();

        }

        private async void button3_Click(object sender, EventArgs e)
        {
            button3.Enabled = false;
            await Message_ToDown();
            button3.ForeColor = Color.Black;
            button3.Enabled = true;
        }

        private void richTextBox1_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                // 这一步非常关键：声明 Enter 键是用于输入的，防止窗体误判为“点击确定按钮”
                e.IsInputKey = true;
            }
        }

        private void richTextBox1_KeyDown(object sender, KeyEventArgs e)
        {
            // 判断是否按下了 Enter 键
            if (e.KeyCode == Keys.Enter)
            {
                // 检查是否同时按下了 Shift 键
                if (e.Modifiers == Keys.Shift)
                {
                    // === 情况 A: Shift + Enter ===
                    // 不做任何拦截，允许 RichTextBox 执行默认的换行操作
                    // 也可以在这里显式添加换行符，但这通常是多余的
                    // richTextBox1.SelectedText = "\r\n"; 
                }
                else
                {
                    // === 情况 B: 单独按 Enter ===
                    e.SuppressKeyPress = true; // 【关键】阻止默认换行行为

                    // 在这里写你的业务逻辑（例如：发送消息、提交表单）
                    button1.PerformClick();
                }
            }
        }

        private async void button5_Click(object sender, EventArgs e)
        {
            if(flowLayoutPanel1.Controls.Count>=10)
            {

                if (MessageBox.Show("如决定关闭当前会话，请点击确定", "提醒", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            }
            ((TabControl)this.Parent!.Parent!).Controls.Remove((TabPage)this.Parent);
            Model.IsDeleted = true;
            await CloseAsync();

        }
    }


}
