using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FINOVA.DataModel.Transactions
{
    public class UpdateTransactionStatusResponse
    {
        public long TransactionId { get; set; }

        public string? RelatedReference { get; set; }

        public string? RefNo1 { get; set; }
        public string? RefNo2 { get; set; }
        public string? RefNo3 { get; set; }
        public string? RefNo4 { get; set; }
        public string? RefNo5 { get; set; }
        public string? RefNo6 { get; set; }
        public string? RefNo7 { get; set; }
        public string? RefNo8 { get; set; }
        public string? RefNo9 { get; set; }

        public int Status { get; set; }

        public DateTime? UpdatedOn { get; set; }

        public long? UpdatedBy { get; set; }
    }
    public class GetDayBookByUserIdResponse
    {
        public string? ServiceName { get; set; }
        public long PartnerId { get; set; }
        public string? OrganisationName { get; set; }

        // Total Transactions
        public long TxnTotalcount { get; set; }
        public decimal TxntotalAmt { get; set; }

        // Successful Transactions
        public long TxnSuccescount { get; set; }
        public decimal TxnSuccesAmt { get; set; }

        // Pending Transactions
        public long TxnPendingcount { get; set; }
        public decimal TxnPendingAmt { get; set; }

        // Failed Transactions
        public long TxnFailurecount { get; set; }
        public decimal TxnFailureAmt { get; set; }

        // Charges
        public decimal Surcharge { get; set; }
        public decimal Commission { get; set; }
    }
}
