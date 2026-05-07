using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace YSJ.Chat
{
    // 消息类型
    public enum MessageType : int
    {
        Text,           // 文本
        Image,          // 图片
        File,           // 文件
    }
    public class ChatMessage
    {
        public long Id { get; set; }
        [NotNull]
        public required Contact? Owner { get; set; }
        public required string Content { get; init; }
        public required MessageType Type { get; init; }
        public required DateTime Time { get; init; }

    }
}
