
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace RetroVideoGameStore.Models
{
    public class Order
    {
        public int Id { get; set; }

        [Required]
        [Display(Name = "First Name")]
        public string FirstName { get; set; } = "";

        [Required]
        [Display(Name = "Last Name")]
        public string LastName { get; set; } = "";

        [Required]
        public string Address { get; set; } = "";

        [Required]
        public string City { get; set; } = "";

        [Required]
        public string Province { get; set; } = "";

        [Required]
        [Display(Name = "Postal Code")]
        public string PostalCode { get; set; } = "";

        [Required]
        public string Phone { get; set; } = "";

        public DateTime OrderDate { get; set; }

        public string CustomerId { get; set; } = "";

        public string CartCustomerId { get; set; } = "";

        [Precision(18, 2)]
        public decimal OrderTotal { get; set; }

        public bool IsPaid { get; set; }

        public string CheckoutToken { get; set; } = "";

        public string? StripeSessionId { get; set; }

        public List<OrderDetail> OrderDetails { get; set; } = new();
    }
}
