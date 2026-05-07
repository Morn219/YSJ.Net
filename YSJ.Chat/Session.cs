using System;
using System.Collections.Generic;
using System.Text;

namespace YSJ.Chat
{
    public class Session
    {
        public int Id { get; set; }
        public bool IsDeleted { get; set; }
        public string? Name { get; set; }
        public IList<Contact> Contacts { get; } = [];
        public IList<ChatMessage> Messages { get; } = [];
    }
}
