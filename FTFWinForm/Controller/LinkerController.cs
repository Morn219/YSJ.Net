using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using YSJ.Chat;
using YSJ.Net;
using YSJ.Net.P2P;

namespace FTFWinForm.Controller
{

    public class LinkerController : IDisposable
    {
        [Flags]
        public enum LinkerType:int
        {
            Public = 1,
            Lan = 2,
        }
        readonly ECDsa _self;
        readonly byte[] _selfPublic;
        readonly Channel<(ECDsa,TaskCompletionSource< Socket>,CancellationToken)> _tasks_lanlinker = Channel.CreateUnbounded<(ECDsa, TaskCompletionSource<Socket>,CancellationToken)>();
        readonly Channel<(ECDsa,TaskCompletionSource<Socket>,CancellationToken)> _tasks_linker = Channel.CreateUnbounded<( ECDsa,TaskCompletionSource<Socket>,CancellationToken)>();
        TaskCompletionSource _task_lanlinker;
        TaskCompletionSource _task_linker;

        EndPoint? TURNEndpoint;

        P2PLANLinker? _LANLinker;
        P2PLinker? _linker;
        int _state_lan, _state_public;

        public event Action<string>? LinkerPublicUpdated;
        public event Action<LinkerType>? OnClosed;
        public bool IsDispoed { get; private set; }
        public LinkerController(ECDsa self)
        {
            _self = self;
            _selfPublic = self.ExportSubjectPublicKeyInfo();
            Properties.Settings1.Default.Reload();

            StartLanlink();
            StartLink();
        }
        [MemberNotNull(nameof(_task_lanlinker))]
        async void StartLanlink()
        {
            _task_lanlinker = new();

            while (true)
            {
        
                TaskCompletionSource<Socket> source;
                var reader = _tasks_lanlinker.Reader;
                ECDsa other;
                CancellationToken token;
                try
                {
                    await  _task_lanlinker.Task;

                    (other ,source,token) = await reader.ReadAsync();
                }
                catch (Exception) { return; }
                WaitTask();
                async void WaitTask()
                {
                   
                    try
                    {
                        var otherPublic = other.ExportSubjectPublicKeyInfo();
                        bool selfIsOne = false;
                        for (int i = 0; i < otherPublic.Length; i++)
                        {
                            if (_selfPublic[i] == otherPublic[i])
                            {
                                continue;
                            }
                            else if (_selfPublic[i] > otherPublic[i])
                            {
                                selfIsOne = true;
                                break;
                            }
                            else
                            {
                                selfIsOne = false;
                                break;
                            }
                        }
                        Span<byte> buffer = stackalloc byte[_selfPublic.Length + otherPublic.Length];
                        if (selfIsOne)
                        {
                            _selfPublic.CopyTo(buffer);
                            otherPublic.CopyTo(buffer[_selfPublic.Length..]);
                        }
                        else
                        {
                            otherPublic.CopyTo(buffer);
                            _selfPublic.CopyTo(buffer[otherPublic.Length..]);
                        }
                        source.SetResult(await _LANLinker!.LinkAsync(buffer,token));
                    }
                    catch (Exception e)
                    {
                        source.SetException(e);
                    }
                }
            }
        }
        [MemberNotNull(nameof(_task_linker))]
        async void StartLink()
        {
            _task_linker = new();
            while (true)
            {
                TaskCompletionSource<Socket> source;
                var reader = _tasks_linker.Reader;
                ECDsa other;
                CancellationToken token;
                try
                {
                    await _task_linker.Task;

                    (other, source,token) = await reader.ReadAsync();
                }
                catch (Exception) { return; }
                WaitTask();
                async void WaitTask()
                {

                    try
                    {
                        var otherPublic = other.ExportSubjectPublicKeyInfo();
                        bool selfIsOne = false;
                        for (int i = 0; i < otherPublic.Length; i++)
                        {
                            if (_selfPublic[i] == otherPublic[i])
                            {
                                continue;
                            }
                            else if (_selfPublic[i] > otherPublic[i])
                            {
                                selfIsOne = true;
                                break;
                            }
                            else
                            {
                                selfIsOne = false;
                                break;
                            }
                        }
                        byte[] buffer = new byte[_selfPublic.Length + otherPublic.Length];
                        if (selfIsOne)
                        {
                            _selfPublic.CopyTo(buffer);
                            otherPublic.CopyTo(buffer.AsSpan(_selfPublic.Length..));
                        }
                        else
                        {
                            otherPublic.CopyTo(buffer);
                            _selfPublic.CopyTo(buffer.AsSpan(otherPublic.Length..));
                        }
                        Socket? socket = null;



                        try
                        {
                            socket = await _linker!.LinkAsync(buffer, token);

                        }
                        catch (TaskCanceledException)
                        {
                            throw;
                        }
                        catch (Exception)
                        {
                            socket = null;
                        }
                        if (socket is null)
                        {
                            CancellationTokenSource source1 = new();
                           
                            _ = Task.Run(async () =>
                            {
                                await Task.Delay(1000 * 10);
                                source1.Cancel();
                            });
                            socket = await TURNClient.LinkAsync(TURNEndpoint!, buffer,source1.Token);
                        }

                        source.SetResult(socket);
                    }
                    catch (Exception e)
                    {
                        source.SetException(e);
                    }
                }
            }
        }
        public async Task OpenAsync(LinkerType type)
        {
            if (type.HasFlag(LinkerType.Lan))
            {
                if (Interlocked.CompareExchange(ref _state_lan, 1, 0) == 0)
                {
                    P2PLANLinker LANLinker = new(P2PLANLinker.SuggestHeader, P2PLANLinker.SuggestPort);
                    try
                    {
                        LANLinker.Init();
                    }
                    catch (Exception)
                    {
                        LANLinker.Dispose();
                        Interlocked.Exchange(ref _state_lan, 0);
                        throw;
                    }
                    _LANLinker = LANLinker;
                    LANLinker.Closed += () =>
                    {
                        _task_lanlinker = new();
                        Interlocked.Exchange(ref _state_lan, 0);

                        OnClosed?.Invoke(LinkerType.Lan);
                    };

                    _task_lanlinker.TrySetResult();
                    
                }

            }
            if (type.HasFlag(LinkerType.Public))
            {
                if (Interlocked.CompareExchange(ref _state_public, 1, 0) == 0)
                {

                    EndPoint linkEndPoint;
                    EndPoint endPoint;
                    
                    if (IPAddress.TryParse(Properties.Settings1.Default.P2PServerHost, out IPAddress? ip))
                    {
                        endPoint = new IPEndPoint(ip, Properties.Settings1.Default.P2PServerPort);
                        linkEndPoint= new IPEndPoint(ip, Properties.Settings1.Default.P2PLinkServerPort);
                        TURNEndpoint = new IPEndPoint(ip, Properties.Settings1.Default.TURNPort);
                    }
                    else
                    {
                        endPoint = new DnsEndPoint(Properties.Settings1.Default.P2PServerHost, Properties.Settings1.Default.P2PServerPort);
                        linkEndPoint = new DnsEndPoint(Properties.Settings1.Default.P2PServerHost, Properties.Settings1.Default.P2PLinkServerPort);
                        TURNEndpoint = new DnsEndPoint(Properties.Settings1.Default.P2PServerHost, Properties.Settings1.Default.TURNPort);
                    }
                    P2PLinker linker = new(new PublicInfo(Properties.Settings1.Default.P2PServerPublic), linkEndPoint);
                    linker.UpdatedPublicKey += x =>
                                      {
                                          LinkerPublicUpdated?.Invoke(x);
                                      };
                    try
                    {
                        await linker.ConnectAsync(endPoint);

                    }
                    catch (Exception e)
                    {
                        linker.Dispose();
                        Interlocked.Exchange(ref _state_public, 0);
                        throw;
                    }
                    _linker = linker;
                    linker.Closed += () =>
                    {
                        _task_linker = new();
                        Interlocked.Exchange(ref _state_public, 0);

                        OnClosed?.Invoke(LinkerType.Public);
                    };

                    _task_linker.TrySetResult();
                }
            }
        }

        public void Close(LinkerType type)
        {
            if (type.HasFlag(LinkerType.Lan))
            {
                _LANLinker?.Dispose();
              
            }
            if (type.HasFlag(LinkerType.Public))
            {
                _linker?.Dispose();
            }
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="id"></param>
        /// <param name="type"></param>
        /// <returns>chatclient已进行初始化，可直接使用</returns>
        /// <exception cref="ArgumentException"></exception>
        public async Task<Socket> LinkAsync(ECDsa other,LinkerType type,CancellationToken token)
        {
       
            ObjectDisposedException.ThrowIf(IsDispoed, this);
            if ((type & (type - 1)) != 0) throw new ArgumentException("具有多个位域", nameof(type));
            TaskCompletionSource< Socket> source = new() ;

            switch (type)
            {
                case LinkerType.Lan:
                    {

                        await _tasks_lanlinker.Writer.WriteAsync((other, source, token), token);


                        return await source.Task;
                    }
                case LinkerType.Public:
                    {

                        await _tasks_linker.Writer.WriteAsync((other, source, token), token);

                        return await source.Task;
                    }
                default:
                    {
                        throw new ArgumentException("未知类型", nameof(type));
                    }
            }
        }

        public void Dispose()
        {
            IsDispoed = true;
            var exception = new ObjectDisposedException(nameof(LinkerController));
            _task_lanlinker.TrySetException(exception);
            _task_linker.TrySetException(exception);
            while (_tasks_lanlinker.Reader.TryRead(out var item))
            {
                item.Item2.TrySetCanceled();
            }
            while (_tasks_linker.Reader.TryRead(out var item))
            {
                item.Item2.TrySetCanceled();
            }
        }
    }
}
