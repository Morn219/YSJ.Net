using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using YSJ.Net.P2P;
using static YSJ.Chat.ChatClient;


namespace YSJ.Chat
{
   
    public sealed class SessionClient<T>:IAsyncDisposable where T : ChatClient
    {
        readonly ReaderWriterLockSlim _lock_clients = new();

        readonly Dictionary<int, SortedList<int , T>> _clients = [];
        
        readonly Channel<string> _messages = Channel.CreateUnbounded<string>();
        readonly Channel<(int, ChatFile,Stream,TaskCompletionSource)> _files= Channel.CreateUnbounded<(int,ChatFile, Stream, TaskCompletionSource)>();
        readonly CancellationTokenSource _tokenSource = new();
        public bool IsDisposed => _tokenSource.IsCancellationRequested;
        public event Action<T,string>? ReceiveMessaged;
        public event Action<T, ReadOnlyMemory<byte>>? RemoteIdentityUpdated;
        public event Action<T, ChatFile>? ReceiveFiled;
        /// <summary>
        /// 对方请求文件时发生，stream使用完后会关闭,如果没有此文件请返回null
        /// </summary>
        public event Func<T,ChatFile, Task<Stream?>>? NeedFiled;

      

        [DisallowNull]
        public ReadOnlyMemory<byte> SelfIdentity
        {
            get;
            set
            {
                field = value;
                _lock_clients.EnterReadLock();
                foreach (var i in _clients)
                {
                    var a_clients = i.Value?.Values;
                    if (a_clients is null || a_clients.Count == 0) continue;
                    a_clients[a_clients.Count - 1].SelfIdentity=field;
                }
                _lock_clients.ExitReadLock();
            }
        }


        public void Init()
        {

            StartSendMessage();
            StartNeedFile();

            async void StartSendMessage()
            {
                var reader = _messages.Reader;
                while (true)
                {
                    string message;
                    try
                    {
                        message = await reader.ReadAsync(_tokenSource.Token);
                    }
                    catch (Exception) { return; }
                    List<T> clients = [];
                    _lock_clients.EnterReadLock();
                    foreach (var i in _clients)
                    {
                        if (i.Value.Count > 0)
                        {
                            clients.Add( i.Value.Values[i.Value.Count - 1]);
                            
                        }
                    }
                    _lock_clients.ExitReadLock();
                    foreach (var i in clients)
                    {
                        try
                        {
                            await i.SendChatMessageAsync(message);
                        }
                        catch (Exception)
                        {
                            i.Dispose();
                        }
                    }
                }
            }
            async void StartNeedFile()
            {
                var reader = _files.Reader;
                while (true)
                {
                    int t;
                    ChatFile file;
                    Stream stream;
                    TaskCompletionSource source;
                    try
                    {
                        (t, file, stream, source) = await reader.ReadAsync(_tokenSource.Token);
                    }
                    catch (Exception) { return; }
                    _lock_clients.EnterReadLock();
                    T client;
                    try
                    {
                        client = _clients[t].Last().Value;
                    }
                    catch (Exception)
                    {
                        source.TrySetCanceled();
                        return;
                    }
                    finally
                    {
                        _lock_clients.ExitReadLock();
                    }
                    try
                    {
                        await client.NeedFileAsync(file, stream);
                    }
                    catch (Exception e)
                    {
                        source.TrySetException(e);
                        continue;
                    }
                    source.TrySetResult();
                }
            }
        }

        public bool IsContain(int id)
        {
            _lock_clients.EnterReadLock();
            if (_clients.ContainsKey(id))
            {
                _lock_clients.ExitReadLock();
                return true;
            }
            else
            {
                _lock_clients.ExitReadLock();
                return false;
            }
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="key">stream的唯一性标识，发送消息时将群发给不同标识的流</param>
        /// <param name="client">添加前请先确保调用init</param>
        /// <param name="rank">当多个stream唯一性标识一样，则优先使用rank更大的流发送</param>
        public void AddClient(int key, T client, int rank)
        {
            _lock_clients.EnterWriteLock();
            try
            {
                if (_clients.TryGetValue(key, out var a_clients))
                {
                    a_clients.Add(rank, client);
                }
                else
                {
                    _clients.Add(key, new() { { rank, client } });
                }
                client.ReceiveMessaged += x => ReceiveMessaged?.Invoke(client, x);
                client.ReceiveFiled += x => ReceiveFiled?.Invoke(client, x);
                client.NeedFiled += async x => NeedFiled is null ? null: await NeedFiled.Invoke(client, x);
                client.RemoteIdentityUpdated += () =>
                {
                    var identity = client.RemoteIdentity;
                    if (identity.HasValue) RemoteIdentityUpdated?.Invoke(client, identity.Value);

                };
            }
            finally
            {
                _lock_clients.ExitWriteLock();
            }

            void _DeleteClient()
            {
                _lock_clients.EnterWriteLock();

                if (_clients.TryGetValue(key, out var a_clients))
                {
                    if (a_clients.TryGetValue(rank, out var _value))
                    {
                        if (_value != client) return;
                        a_clients.Remove(rank);
                        _lock_clients.ExitWriteLock();
                        _value.ClearEvent();
                        return;
                    }
                    else
                    {
                        _lock_clients.ExitWriteLock();
                        return;
                    }
                }
                else
                {
                    _lock_clients.ExitWriteLock();
                    return;
                }
            }
            client.Closed +=_DeleteClient;
            if (client.IsDispoed)
            {
                _DeleteClient();
            }
        }
        public T? DeleteClient(int key, int rank)
        {
            _lock_clients.EnterWriteLock();

            if (_clients.TryGetValue(key, out var a_clients))
            {
                if (a_clients.TryGetValue(rank, out var _value))
                {
                    a_clients.Remove(rank);
                    _lock_clients.ExitWriteLock();
                    _value.ClearEvent();
                    return _value;
                }
                else
                {
                    _lock_clients.ExitWriteLock();
                    return null;
                }
            }
            else
            {
                _lock_clients.ExitWriteLock();
                return null;
            }


        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="key"></param>
        /// <returns>返回值请检查是否为empty</returns>
        public T[] DeleteClients(int key)
        {
            _lock_clients.EnterWriteLock();

            if (_clients.TryGetValue(key, out var a_clients))
            {
                _clients.Remove(key);
                _lock_clients.ExitWriteLock();
                T[] tem_clients= [.. a_clients.Values];
                foreach (var i in tem_clients) i.ClearEvent();
                return tem_clients;
            }
            else
            {
                _lock_clients.ExitWriteLock();
                return [];
            }

        }

        public Task DisposeClient(int key, int rank)
        {

            var client=DeleteClient(key, rank);
            if(client is null)return Task.CompletedTask;
            TaskCompletionSource source = new();
            client.Closed += source.SetResult;

            client.Dispose();
            if (client.IsDispoed) source.SetResult();
            return source.Task;
        }

        public async Task DisposeClients(int key)
        {
            var clients= DeleteClients(key);
            if (clients.Length == 0) return;
            List<Task> tasks = [];
            foreach (var i in clients)
            {
                TaskCompletionSource source = new();
                i.Closed += source.SetResult;

                i.Dispose();
                if (i.IsDispoed) source.SetResult();
                tasks.Add(source.Task);
            }
            await Task.WhenAll(tasks);
        }
        /// <summary>
        /// ==DisposeAll
        /// </summary>
        /// <returns></returns>
        public async ValueTask DisposeAsync()
        {
            _tokenSource.Cancel();
            _lock_clients.EnterWriteLock();
            List<Task> tasks = [];
            foreach (var i in _clients)
            {
                foreach (var ii in i.Value)
                {
                    TaskCompletionSource source = new();
                    ii.Value.Closed += source.SetResult;

                    ii.Value.Dispose();
                    if (ii.Value.IsDispoed) source.SetResult();
                    tasks.Add(source.Task);
                }

            }
            _lock_clients.ExitWriteLock();
            await Task.WhenAll(tasks);
        }
        /// <summary>
        /// 支持多线程,不会有异常
        /// </summary>
        /// <param name="message"></param>
        /// <returns></returns>
        public async Task SendChatMessageAsync(string message)
        { 
            await _messages.Writer.WriteAsync(message);
        }

        /// <summary>
        /// 支持多线程，有异常，除了chatfileException，其他异常建议调用T.Dispose()
        /// </summary>
        /// <param name="id"></param>
        /// <param name="chatFile"></param>
        /// <param name="stream"></param>
        /// <returns></returns>
        public async Task NeedFileAsync(int id, ChatFile chatFile, Stream stream)
        {
            TaskCompletionSource source = new();
            await _files.Writer.WriteAsync((id, chatFile, stream, source));
            await source.Task;
        }
        /// <summary>
        /// 支持多线程不会有异常
        /// </summary>
        /// <param name="file"></param>
        /// <returns></returns>
        public async Task SendFileAsync(ChatFile file)
        {
            List<T> clients = [];
            _lock_clients.EnterReadLock();
            foreach (var i in _clients)
            {
                if (i.Value.Count > 0)
                {
                    clients.Add(i.Value.Values[i.Value.Count - 1]);

                }
            }
            _lock_clients.ExitReadLock();
            foreach (var i in clients)
            {
                try
                {
                    await i.SendFileAsync(file);
                }
                catch (Exception)
                {
                    i.Dispose();
                }
            }
        }
    }
   
}
