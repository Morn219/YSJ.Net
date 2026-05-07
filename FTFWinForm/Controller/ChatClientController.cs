using FTFWinForm.Models;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using YSJ.Chat;
using YSJ.Net.P2P;

namespace FTFWinForm.Controller
{
    public class ChatClientController(IP2PStream p2pStream,Contact contact) : ChatClient(p2pStream)
    {
        public Contact Remote { get; } = contact;
    }
}
