using System;
using System.Collections.Generic;
using System.Text;

namespace CafeTime.Server.PaymentStrategies
{
    public class PaymentContext
    {
        private IPaymentStrategy _paymentStrategy;

        public void SetPaymentStrategy(IPaymentStrategy paymentStrategy)
        {
            _paymentStrategy = paymentStrategy;
        }

        public PaymentResult ProcessPayment(decimal amount, string transactionDetails = "")
        {
            if (_paymentStrategy == null)
                throw new InvalidOperationException("Payment strategy not set");

            try
            {
                string transactionId = _paymentStrategy.ProcessPayment(amount, transactionDetails);
                decimal transactionFee = _paymentStrategy.CalculateTransactionFee(amount);
                decimal netAmount = amount - transactionFee;

                return new PaymentResult
                {
                    Success = true,
                    TransactionId = transactionId,
                    PaymentMethod = _paymentStrategy.GetPaymentMethod(),
                    TransactionFee = transactionFee,
                    NetAmount = netAmount,
                    Message = $"Payment processed via {_paymentStrategy.GetPaymentMethod()}"
                };
            }
            catch (Exception ex)
            {
                return new PaymentResult
                {
                    Success = false,
                    Message = $"Payment failed: {ex.Message}"
                };
            }
        }
    }

    public class PaymentResult
    {
        public bool Success { get; set; }
        public string TransactionId { get; set; }
        public string PaymentMethod { get; set; }
        public decimal TransactionFee { get; set; }
        public decimal NetAmount { get; set; }
        public string Message { get; set; }
    }
}
