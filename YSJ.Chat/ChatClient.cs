using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.IO.Enumeration;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using YSJ.Net.P2P;

namespace YSJ.Chat
{
    public  class ChatClient(IP2PStream p2pStream) : P2PClient(p2pStream)
    {

        const int MESSAGE_STRING = 1;
        const int MESSAGE_FILERAW = 2;
        const int MESSAGE_SENDFILE = 3;
        const int MESSAGE_NEEDFILE = 4;
        const int MESSAGE_IDENTITY = 5;
        /// <summary>
        /// 单位char
        /// </summary>

        public  readonly record struct ChatFile
        {
            
            public readonly byte[] SHA256 { get; init; }
            public readonly long Size { get; init; }
            public readonly long CurrentSize { get; init; }
            /// <summary>
            /// 包含文件路径
            /// </summary>
            public readonly string FullName { get; init; }



            internal readonly byte[] ToBytes(byte flag)
            {
                byte[] fileName = UTF8Encoding.UTF8.GetBytes(FullName);
                int length = 1 + 32 + fileName.Length + 8 + 8;
                byte[] buffer = new byte[length];
                buffer[0] = flag;
                SHA256.CopyTo(buffer.AsSpan(1, 32));
                BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(33), Size);
                BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(33 + 8), CurrentSize);
                fileName.CopyTo(buffer.AsSpan(33 + 8+8));

                return buffer;
            }

            /// <summary>
            /// base64(sha256)|size.tostring()|fullname
            /// </summary>
            /// <returns></returns>
            public readonly override string ToString()
            {
                return Convert.ToBase64String(SHA256) + "|" + Size.ToString() +"|"+ FullName;
            }
            public static ChatFile FromString(string string_file)
            {
               
                string[]values=string_file.Split("|");
                if (values.Length != 3) throw new ArgumentException("格式不对",nameof(string_file));
               
                var sha256=Convert.FromBase64String(values[0]);
                if (sha256.Length != 32) throw new ArgumentException("格式不对", nameof(string_file));
                long size = long.Parse(values[1]);
 
                string fullname=Path.GetFullPath(values[2]);
                return new ChatFile() { SHA256 = sha256, Size = size ,FullName=fullname};

            }
        }



        public event Action<string>? ReceiveMessaged;
    
        public event Action<ChatFile>? ReceiveFiled;
        /// <summary>
        /// 对方请求文件时发生，stream使用完后会关闭,如果没有此文件请返回null
        /// </summary>
        public event Func<ChatFile,Task<Stream?>>? NeedFiled;
        public event Action? RemoteIdentityUpdated;

        internal void ClearEvent()
        {
            ReceiveMessaged = null;
            ReceiveFiled = null;
            NeedFiled = null;
            RemoteIdentityUpdated = null;
        }

        /// <summary>
        /// 单位：字节
        /// </summary>
        public int MaxMessageLength
        {
            get;
            init
            {
                field = value < 1024 ? 1024 : value;
            }
        } = 1024*1024*10;
        [DisallowNull]
        public ReadOnlyMemory<byte> SelfIdentity
        {
            get;
            set
            {
                field = value;
                byte[] buffer = new byte[value.Length + 1];
                buffer[0] = MESSAGE_IDENTITY;
                value.CopyTo(buffer.AsMemory(1..));
                Task.Run(async() =>
                {
                    try
                    {
                        await SendMessageAsync(buffer);
                    }
                    catch (Exception)
                    {
                        Dispose(true);
                        return;
                    }
                });
            }
        }

        public ReadOnlyMemory<byte>? RemoteIdentity { get; private set; }

        record RFile(TaskCompletionSource Source, Stream FileStream, ChatFile File);

        RFile? _rFile;
       

        volatile bool _isNeedFile;
        byte[]? _messageBuffer;
        int _messageBuffer_index;

        


        /// <summary>
        /// 不支持多线程同时操作
        /// </summary>
        /// <param name="message">支持string.empty</param>
        /// <returns></returns>
        public async Task SendChatMessageAsync(string message)
        {
            
            var data=UTF8Encoding.UTF8.GetBytes(message);
            int length = data.Length + 1+4;
            byte[] buffer = new byte[length];
            buffer[0] = MESSAGE_STRING;
            BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(1), data.Length);
            data.CopyTo(buffer.AsSpan(5, data.Length));
            
            int index = 0;
            while (index!=length)
            {
                if ((length - index) > (BUFFERSIZE-1))
                {
                    Memory<byte> tem_data;
                    if (index != 0)
                    {

                        tem_data =buffer.AsMemory(index - 1, BUFFERSIZE);
                        tem_data.Span[0] = MESSAGE_STRING; 
                        index += (BUFFERSIZE-1);
                    }
                    else
                    {
                        tem_data = buffer.AsMemory(0,BUFFERSIZE);
                        index += BUFFERSIZE;
                    }
                    await SendMessageAsync(tem_data);
                   
                }
                else
                {
                    if (index != 0)
                    {
                        buffer[index - 1] = MESSAGE_STRING;
                        await SendMessageAsync(buffer.AsMemory((index - 1)..length));
                    }
                    else
                    {
                        await SendMessageAsync(buffer);
                    }
                    index = length;
                }
            }
        }
        /// <summary>
        /// 如果对方需要接收，在对方同意接收后，则会触发NeedFiled事件
        /// </summary>
        /// <param name="file"></param>
        /// <returns></returns>
        public async Task SendFileAsync(ChatFile file)
        {
            await SendMessageAsync(file.ToBytes(MESSAGE_SENDFILE));
        }

        /// <summary>
        /// 不支持多线程操作,如果task有异常说明文件不完整或哈希不准确，请及时删除磁盘中的文件
        /// </summary>
        /// <param name="file"></param>
        /// <param name="fileStream"></param>
        /// <returns></returns>
        public async Task NeedFileAsync(ChatFile file, Stream fileStream)
        {
          
            _rFile = new(new(), fileStream, file);
            await SendMessageAsync(file.ToBytes(MESSAGE_NEEDFILE));
            await _rFile.Source.Task;
        }

        protected override void OnClosed()
        {
            if (_rFile is not null)
            {
                _rFile.FileStream.Flush();
                _rFile?.Source.TrySetCanceled();
            }
           
            base.OnClosed();
        }
        


        protected override async Task OnReceiveMessage(Memory<byte> data)
        {
            int flag = data.Span[0];
            switch (flag)
            {
                case MESSAGE_STRING:
                    {
                        if (_messageBuffer is null)
                        {
                            int length;
                            try
                            {
                                length = BinaryPrimitives.ReadInt32LittleEndian(data.Span[1..]);
                            }
                            catch (Exception)
                            {
                                Dispose(false);
                                return;
                            }
                            if (length > MaxMessageLength)
                            {
                                Dispose(false);
                                return;
                            }

                            if (length == data.Length - 5)
                            {
                                ReceiveMessaged?.Invoke(UTF8Encoding.UTF8.GetString(data.Span[5..]));
                                return;
                            }
                            else if (length > data.Length - 5)
                            {
                                _messageBuffer = new byte[length];
                                data[5..].CopyTo(_messageBuffer);
                                _messageBuffer_index = data.Length - 5;
                                return;
                            }
                            else
                            {
                                Dispose(false);
                                return;
                            }
                        }
                        else
                        {
                            if (data.Length - 1 + _messageBuffer_index == _messageBuffer.Length)
                            {
                                data[1..].CopyTo(_messageBuffer.AsMemory(_messageBuffer_index));
                                ReceiveMessaged?.Invoke(UTF8Encoding.UTF8.GetString(_messageBuffer));
                                _messageBuffer = null;
                                _messageBuffer_index = 0;
                                return;
                            }
                            else if (data.Length - 1 + _messageBuffer_index < _messageBuffer.Length)
                            {
                                data[1..].CopyTo(_messageBuffer.AsMemory(_messageBuffer_index));
                                _messageBuffer_index += (data.Length - 1);
                                return;
                            }
                            else
                            {
                                Dispose(false);
                                return;
                            }
                        }
                    }
                case MESSAGE_SENDFILE:
                    {
                        if (data.Length <= 1+32+8+8)
                        {
                            Dispose(false);
                            return;
                        }
                        string? filename=UTF8Encoding.UTF8.GetString(data.Span[49..]);
                        try
                        {
                            filename = Path.GetFullPath(filename);
                        }
                        catch (Exception)
                        {
                            Dispose(false);
                            return;
                        }
                        if (string.IsNullOrEmpty(filename)||!Path.HasExtension(filename))
                        {
                            Dispose(false);
                            return;
                        }
                        long size = BinaryPrimitives.ReadInt64LittleEndian(data.Span[33..]);
                        if (size <= 0)
                        {
                            Dispose(false);
                            return;
                        }
                        var hash = data[1..33].ToArray();
                        ReceiveFiled?.Invoke(new ChatFile() { SHA256 = hash, FullName = filename, Size = size });
                        return;
                    }
                case MESSAGE_NEEDFILE:
                    {
                        if (_isNeedFile)
                        {
                            Dispose(false);
                            return;
                        }
                        if (data.Length <= 1 + 32 + 8+8)
                        {
                            Dispose(false);
                            return;
                        }
                        string? filename = UTF8Encoding.UTF8.GetString(data.Span[49..]);
                        try
                        {
                            filename = Path.GetFullPath(filename);
                        }
                        catch (Exception)
                        {
                            Dispose(false);
                            return;
                        }
                        if (string.IsNullOrEmpty(filename))
                        {
                            Dispose(false);
                            return;
                        }
                        long size = BinaryPrimitives.ReadInt64LittleEndian(data.Span[33..]);
                        long currentSize = BinaryPrimitives.ReadInt64LittleEndian(data.Span[41..]);
                        if (size <= 0||currentSize<0||currentSize>=size)
                        {
                            Dispose(false);
                            return;
                        }
                        var hash = data[1..33].ToArray();
                        var stream=NeedFiled is null?null:await NeedFiled.Invoke(new ChatFile() { SHA256 = hash, FullName = filename, Size = size,CurrentSize=currentSize });
                        if (stream is null)
                        {
                            byte[] s_buffer = [MESSAGE_FILERAW];
                            await SendMessageAsync(s_buffer);
                            return;
                        }
                        else
                        {
                            StartSendFile(stream);
                            return;
                            async void StartSendFile(Stream filestream)
                            {
                                using var stream = filestream;
                                _isNeedFile = true;
                                byte[] file_buffer = new byte[BUFFERSIZE-1024];

                                while (true)
                                {
                                    file_buffer[0] = MESSAGE_FILERAW;
                                    int count;
                                    try
                                    {
                                        count = await stream.ReadAsync(file_buffer.AsMemory(1..));
                                    }
                                    catch (Exception)
                                    {
                                        try
                                        {
                                            await SendMessageAsync(file_buffer.AsMemory(..1));
                                        }
                                        catch (Exception)
                                        {
                                            Dispose(false);
                                        }
                                        break;
                                    }
                                    try
                                    {
                                        await SendMessageAsync(file_buffer.AsMemory(..(1 + count)));
                                    }
                                    catch (Exception )
                                    {
                                        Dispose(false);
                                        return;
                                    }
                                    if (count == 0) break;
                                }
                                _isNeedFile = false;
                            }
                        }
                    }
                case MESSAGE_FILERAW:
                    {
                        RFile? rFile = _rFile;
                        if (data.Length == 1)
                        {
                            _rFile = null;
                            if (rFile is not null)
                            {
                                await rFile.FileStream.FlushAsync();
                                rFile.FileStream.Position = 0;
                                
                                var hash = await SHA256.HashDataAsync(rFile.FileStream);
                                if (!hash.SequenceEqual(rFile.File.SHA256))
                                {
                                    rFile.Source?.SetException(new ChatFileException("文件失效，无法下载")  );

                                }
                                else
                                {
                                    rFile.Source.SetResult();
                                }
                                
                            }
                            return;
                        }
                        if (rFile is null||(rFile.FileStream.Position+data.Length-1)>rFile.File.Size)
                        {
                            Dispose(false);
                            return;
                        }
                        await rFile.FileStream.WriteAsync(data[1..]);
                        return;
                    }
                case MESSAGE_IDENTITY:
                    {
                        RemoteIdentity = data[1..].ToArray();
                        RemoteIdentityUpdated?.Invoke();
                        return;
                    }
                default:
                    { 
                        Dispose (false);
                        return;
                    }
            }
        }

        
    }

    /// <summary>
    /// 接收的文件哈希值比对不一致,或者对方拒绝发送文件
    /// </summary>
    public class ChatFileException(string message) : Exception(message)
    { 
    
    }
}
