using System;
using System.Collections.Generic;
using System.Linq;

namespace MedicalWarehouse
{
    public static class Validator
    {
        public static bool ValidateName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 200;
        public static bool ValidatePositive(int value) => value > 0;
        public static bool ValidateNonNegative(int value) => value >= 0;
    }

    public class StockEventArgs : EventArgs
    {
        public Guid ItemId { get; }
        public string ItemName { get; }
        public int CurrentQuantity { get; }
        public string Message { get; }

        public StockEventArgs(Guid itemId, string itemName, int currentQuantity, string message)
        {
            ItemId = itemId;
            ItemName = itemName;
            CurrentQuantity = currentQuantity;
            Message = message;
        }
    }

    public interface IInventoryItem
    {
        Guid Id { get; }
        string Name { get; }
        int Quantity { get; }
        int ReorderLevel { get; }
        void ReduceQuantity(int amount);
        void IncreaseQuantity(int amount);
        string GetDetails();
    }

    public abstract class InventoryItemBase : IInventoryItem
    {
        private readonly Guid _id;
        private string _name;
        private int _quantity;
        private readonly int _reorderLevel;

        public delegate void StockAlertHandler(object sender, StockEventArgs e);
        public event StockAlertHandler? StockLow;

        public Guid Id => _id;
        public string Name
        {
            get => _name;
            set
            {
                if (!Validator.ValidateName(value)) throw new ArgumentException("Invalid name");
                _name = value;
            }
        }
        public int Quantity
        {
            get => _quantity;
            private set
            {
                if (!Validator.ValidateNonNegative(value)) throw new ArgumentException("Quantity must be >= 0");
                _quantity = value;
            }
        }
        public int ReorderLevel => _reorderLevel;

        protected InventoryItemBase(string name, int initialQuantity, int reorderLevel)
        {
            if (!Validator.ValidateName(name)) throw new ArgumentException("Invalid name");
            if (!Validator.ValidateNonNegative(initialQuantity)) throw new ArgumentException("initialQuantity must be >= 0");
            if (reorderLevel < 0) throw new ArgumentException("reorderLevel must be >= 0");

            _id = Guid.NewGuid();
            _name = name;
            _quantity = initialQuantity;
            _reorderLevel = reorderLevel;
        }

        public void ReduceQuantity(int amount)
        {
            if (!Validator.ValidatePositive(amount)) throw new ArgumentException("amount must be > 0");
            if (amount > Quantity) throw new InvalidOperationException("Not enough stock");
            Quantity -= amount;
            if (Quantity <= ReorderLevel)
            {
                OnStockLow(new StockEventArgs(Id, Name, Quantity, $"Stock low for {Name}: {Quantity} <= {ReorderLevel}"));
            }
        }

        public void IncreaseQuantity(int amount)
        {
            if (!Validator.ValidatePositive(amount)) throw new ArgumentException("amount must be > 0");
            Quantity += amount;
        }

        protected virtual void OnStockLow(StockEventArgs e)
        {
            StockLow?.Invoke(this, e);
        }

        public abstract void Use();
        public virtual string GetDetails()
        {
            return $"[{GetType().Name}] Id={Id} Name={Name} Qty={Quantity} ReorderLevel={ReorderLevel}";
        }
    }

    public class MedicalDevice : InventoryItemBase
    {
        private string _serialNumber;
        public string SerialNumber
        {
            get => _serialNumber;
            set
            {
                if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Serial number required");
                _serialNumber = value;
            }
        }

        public MedicalDevice(string name, int initialQuantity, int reorderLevel, string serialNumber)
            : base(name, initialQuantity, reorderLevel)
        {
            SerialNumber = serialNumber;
        }

        public override void Use()
        {
            Console.WriteLine($"Using medical device {Name} (SN: {SerialNumber}) - perform safety check.");
        }

        public override string GetDetails() => base.GetDetails() + $" SN={SerialNumber}";
    }

    public class Consumable : InventoryItemBase
    {
        public DateTime? ExpiryDate { get; private set; }
        public Consumable(string name, int initialQuantity, int reorderLevel, DateTime? expiryDate = null)
            : base(name, initialQuantity, reorderLevel)
        {
            ExpiryDate = expiryDate;
        }

        public override void Use()
        {
            Console.WriteLine($"Consume item {Name}. Remaining quantity may reduce.");
        }

        public override string GetDetails() => base.GetDetails() + (ExpiryDate.HasValue ? $" Expiry={ExpiryDate:yyyy-MM-dd}" : "");
    }

    public class Pharmaceutical : InventoryItemBase
    {
        public string DoseForm { get; private set; }
        public Pharmaceutical(string name, int initialQuantity, int reorderLevel, string doseForm)
            : base(name, initialQuantity, reorderLevel)
        {
            if (string.IsNullOrWhiteSpace(doseForm)) throw new ArgumentException("doseForm required");
            DoseForm = doseForm;
        }

        public override void Use()
        {
            Console.WriteLine($"Dispensing pharmaceutical {Name} ({DoseForm}).");
        }

        public override string GetDetails() => base.GetDetails() + $" DoseForm={DoseForm}";
    }

    public class Warehouse
    {
        private readonly List<InventoryItemBase> _items = new();
        private static int _totalItemCount = 0;
        public static int TotalItemCount => _totalItemCount;
        public IEnumerable<InventoryItemBase> Items => _items.AsReadOnly();

        public void AddItem(InventoryItemBase item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            _items.Add(item);
            _totalItemCount++;
            item.StockLow += HandleStockLow;
        }

        public void RemoveItem(Guid id)
        {
            var it = _items.FirstOrDefault(i => i.Id == id);
            if (it != null)
            {
                it.StockLow -= HandleStockLow;
                _items.Remove(it);
                _totalItemCount = Math.Max(0, _totalItemCount - 1);
            }
        }

        public void ProcessAll()
        {
            foreach (var item in _items)
            {
                Console.WriteLine(item.GetDetails());
                item.Use();
            }
        }

        public void DispatchItem(Guid id, int amount)
        {
            var it = _items.FirstOrDefault(i => i.Id == id);
            if (it == null) throw new InvalidOperationException("Item not found");
            it.ReduceQuantity(amount);
        }

        private void HandleStockLow(object? sender, StockEventArgs e)
        {
            Console.WriteLine($"[ALERT] {e.Message} (Item: {e.ItemName} - Qty: {e.CurrentQuantity})");
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("Starting Medical Warehouse Demo...\n");
            var warehouse = new Warehouse();

            var dev = new MedicalDevice("Infusion Pump", 5, 2, "SN-IFP-001");
            var gauze = new Consumable("Sterile Gauze", 100, 20, DateTime.UtcNow.AddYears(2));
            var med = new Pharmaceutical("Paracetamol", 200, 50, "Tablet");

            dev.StockLow += (s, e) => Console.WriteLine($"[Event Received in Main] {e.Message}");

            warehouse.AddItem(dev);
            warehouse.AddItem(gauze);
            warehouse.AddItem(med);

            Console.WriteLine($"TotalItemCount (static) = {Warehouse.TotalItemCount}\n");
            warehouse.ProcessAll();

            Console.WriteLine("\nDispatching 4 infusion pumps (should trigger low stock alert)...");
            warehouse.DispatchItem(dev.Id, 4);

            Console.WriteLine("\nDispatching 60 Paracetamol tablets...");
            warehouse.DispatchItem(med.Id, 60);

            Console.WriteLine("\nFinal state:");
            warehouse.ProcessAll();

            Console.WriteLine("\nDemo finished.");
        }
    }
}
