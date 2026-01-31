using System;
using System.Collections.Generic;
using System.Text;

namespace CafeTime.Server.PaymentStrategies
{
    public class CashPaymentStrategy : IPaymentStrategy
    {
        public string ProcessPayment(decimal amount, string transactionDetails)
        {
            // Cash payment doesn't need external processing
            return $"CASH-{DateTime.Now:yyyyMMddHHmmss}{new Random().Next(1000, 9999)}";
        }

        public decimal CalculateTransactionFee(decimal amount)
        {
            // No transaction fee for cash
            return 0;
        }

        public string GetPaymentMethod()
        {
            return "Cash";
        }
    }
}