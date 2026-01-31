using System;
using System.Collections.Generic;
using System.Text;

namespace CafeTime.Server.PaymentStrategies
{
    public interface IPaymentStrategy
    {
        string ProcessPayment(decimal amount, string transactionDetails);
        decimal CalculateTransactionFee(decimal amount);
        string GetPaymentMethod();
    }
}