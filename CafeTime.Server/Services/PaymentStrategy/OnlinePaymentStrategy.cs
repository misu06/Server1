using System;
using System.Collections.Generic;
using System.Text;

namespace CafeTime.Server.PaymentStrategies
{
    public class OnlinePaymentStrategy : IPaymentStrategy
    {
        public string ProcessPayment(decimal amount, string transactionDetails)
        {
            // Simulate online payment processing
            if (amount <= 0)
                throw new ArgumentException("Invalid amount");

            // Generate mock transaction ID
            return $"ONLINE-{DateTime.Now:yyyyMMddHHmmss}{new Random().Next(1000, 9999)}";
        }

        public decimal CalculateTransactionFee(decimal amount)
        {
            // Online payment fee: 1.5% of transaction
            return amount * 0.015m;
        }

        public string GetPaymentMethod()
        {
            return "Online";
        }
    }
}
