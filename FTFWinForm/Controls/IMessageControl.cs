using FTFWinForm.Models;
using System;
using System.Collections.Generic;
using System.Text;
using YSJ.Chat;

namespace FTFWinForm.Controls
{
    public interface IMessageControl
    {
        ChatMessage? Message { get; }

    }
}
