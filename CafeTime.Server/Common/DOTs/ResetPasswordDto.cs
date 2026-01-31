using System;
using System.Collections.Generic;
using System.Text;

// Server/DTOs/ResetPasswordData.cs
using System.Text.Json.Serialization;

namespace CafeTime.Server.Common.DTOs
{
    public class ResetPasswordData
    {
        [JsonPropertyName("userId")]
        public int UserId { get; set; }

        [JsonPropertyName("newPassword")]
        public string NewPassword { get; set; }
    }
}
