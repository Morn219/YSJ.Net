using System;
using System.Collections.Generic;
using System.Text;

namespace YSJ.Chat
{
    // 联系人实体
    public class Contact
    {

        public int Id { get; set; }                   // ID
        public required string PublicKey { get; set; }
        public Session? Session { get; set; }
        public bool IsDeleted { get; set; }
        public string? Name { get; set; }              // 联系人名称
        public string? Avatar { get; set; }             // 头像文件名称
        public string? Status { get; set; }            // 状态/签名

    }
}
