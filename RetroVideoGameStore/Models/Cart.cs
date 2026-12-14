
using Microsoft.EntityFrameworkCore;

namespace RetroVideoGameStore.Models
{
    public class Cart
    {
        public int Id { get; set; }

        public int ProductId { get; set; }

        public Product? Product { get; set; }

        public int Quantity { get; set; }

        [Precision(18, 2)]
        public decimal Price { get; set; }

        public string CustomerId { get; set; } = "";

        public DateTime DateCreated { get; set; }
    }
}
