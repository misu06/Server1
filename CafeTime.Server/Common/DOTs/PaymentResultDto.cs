using System;
using System.Collections.Generic;
using System.Text;

// DTOs/PaymentResultDto.cs
namespace CafeTime.Server.Common.DTOs
{
    public class PaymentResultDto
    {
        public bool Success { get; set; }
        public string TransactionId { get; set; }
        public string PaymentMethod { get; set; }
        public decimal TransactionFee { get; set; }
        public decimal NetAmount { get; set; }
        public string Message { get; set; }
    }
}
