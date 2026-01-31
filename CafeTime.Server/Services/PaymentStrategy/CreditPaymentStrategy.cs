using System;
using System.Collections.Generic;
using System.Text;

namespace CafeTime.Server.PaymentStrategies
{
    public class CreditCardPaymentStrategy : IPaymentStrategy
    {
        public string ProcessPayment(decimal amount, string transactionDetails)
        {
            // Simulate credit card processing
            // In real app, integrate with payment gateway
            if (amount <= 0)
                throw new ArgumentException("Invalid amount");

            // Generate mock transaction ID
            return $"CC-{DateTime.Now:yyyyMMddHHmmss}{new Random().Next(1000, 9999)}";
        }

        public decimal CalculateTransactionFee(decimal amount)
        {
            // Credit card fee: 2.5% of transaction
            return amount * 0.025m;
        }

        public string GetPaymentMethod()
        {
            return "Credit Card";
        }
    }
}
