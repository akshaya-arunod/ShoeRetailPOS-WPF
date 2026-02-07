using ShoeRetailPOS.Data;
using ShoeRetailPOS.Models;
using ShoeRetailPOS.ViewModels.Base;
using ShoeRetailPOS.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;

namespace ShoeRetailPOS.ViewModels
{
    public class DashboardViewModel : ViewModelBase, INotifyPropertyChanged
    {
        // =========================
        // COLLECTIONS
        // =========================
        public ObservableCollection<Product> Products { get; } = new();
        private List<Product> _allProducts = new();
        public ObservableCollection<Product> CartItems { get; } = new();

        // =========================
        // SEARCH
        // =========================
        private string _searchText;
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText != value)
                {
                    _searchText = value;
                    OnPropertyChanged();
                    ApplySearchFilter();
                }
            }
        }

        // =========================
        // COMMANDS
        // =========================
        public ICommand OpenProductDetailsCommand { get; }
        public ICommand IncreaseQuantityCommand { get; }
        public ICommand DecreaseQuantityCommand { get; }
        public ICommand RemoveFromCartCommand { get; }

        // =========================
        // CONSTRUCTOR
        // =========================
        public DashboardViewModel()
        {
            OpenProductDetailsCommand = new RelayCommand(OpenProductDetails);
            IncreaseQuantityCommand = new RelayCommand(IncreaseQuantity);
            DecreaseQuantityCommand = new RelayCommand(DecreaseQuantity);
            RemoveFromCartCommand = new RelayCommand(RemoveFromCart);

            LoadProducts();
        }

        // =========================
        // LOAD PRODUCTS
        // =========================
        private void LoadProducts()
        {
            try
            {
                var repo = new ProductRepository();
                _allProducts = repo.GetActiveProducts();

                Products.Clear();
                foreach (var p in _allProducts)
                    Products.Add(p);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Failed to load products.\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // =========================
        // SEARCH FILTER
        // =========================
        private void ApplySearchFilter()
        {
            Products.Clear();

            if (string.IsNullOrWhiteSpace(SearchText))
            {
                foreach (var p in _allProducts)
                    Products.Add(p);
                return;
            }

            var filtered = _allProducts
                .Where(p => p.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var p in filtered)
                Products.Add(p);
        }

        // =========================
        // OPEN PRODUCT DETAILS
        // =========================
        private void OpenProductDetails(object parameter)
        {
            if (parameter is not Product product)
                return;

            var sizes = GetSizesForProduct(product.ProductId);

            var window = new ProductDetailsWindow(product, sizes)
            {
                Owner = Application.Current.MainWindow
            };

            if (window.ShowDialog() == true)
            {
                var existing = CartItems.FirstOrDefault(p =>
                    p.ProductId == product.ProductId &&
                    p.SelectedSize == window.SelectedSize);

                var repo = new ProductRepository();
                var size = sizes.First(s => s.SizeValue == window.SelectedSize);

                int availableStock = repo.GetAvailableStock(product.ProductId, size.SizeId);
                int cartQty = existing?.Quantity ?? 0;

                if (cartQty + window.Quantity > availableStock)
                {
                    MessageBox.Show(
                        $"Only {availableStock - cartQty} items available in stock",
                        "Stock Limit",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );
                    return;
                }

                if (existing != null)
                {
                    existing.Quantity += window.Quantity;
                }
                else
                {
                    var cartProduct = new Product
                    {
                        ProductId = product.ProductId,
                        Name = product.Name,
                        Price = product.Price,
                        Color = product.Color,
                        Images = product.Images,
                        MainCategory = product.MainCategory,
                        Description = product.Description,
                        IsActive = product.IsActive,
                        SelectedSize = window.SelectedSize,
                        Quantity = window.Quantity
                    };

                    CartItems.Add(cartProduct);
                }

                OnPropertyChanged(nameof(Subtotal));
                OnPropertyChanged(nameof(Total));
            }
        }

        // =========================
        // BARCODE / SKU SUPPORT
        // =========================
        public void TryOpenProductBySku(string sku)
        {
            var repo = new ProductRepository();
            var result = repo.GetProductBySku(sku);

            if (result == null)
                return;

            var (product, size) = result.Value;
            var sizes = GetSizesForProduct(product.ProductId);

            var window = new ProductDetailsWindow(product, sizes)
            {
                Owner = Application.Current.MainWindow
            };

            window.SelectedSizeTemp = size.SizeValue;

            if (window.ShowDialog() == true)
            {
                var existing = CartItems.FirstOrDefault(p =>
                    p.ProductId == product.ProductId &&
                    p.SelectedSize == window.SelectedSize);

                int availableStock = repo.GetAvailableStock(product.ProductId, size.SizeId);
                int cartQty = existing?.Quantity ?? 0;

                if (cartQty + window.Quantity > availableStock)
                {
                    MessageBox.Show(
                        $"Only {availableStock - cartQty} items available in stock",
                        "Stock Limit",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );
                    return;
                }

                if (existing != null)
                {
                    existing.Quantity += window.Quantity;
                }
                else
                {
                    var cartProduct = new Product
                    {
                        ProductId = product.ProductId,
                        Name = product.Name,
                        Price = product.Price,
                        Color = product.Color,
                        Images = product.Images,
                        MainCategory = product.MainCategory,
                        Description = product.Description,
                        IsActive = product.IsActive,
                        SelectedSize = window.SelectedSize,
                        Quantity = window.Quantity
                    };

                    CartItems.Add(cartProduct);
                }

                OnPropertyChanged(nameof(Subtotal));
                OnPropertyChanged(nameof(Total));
            }

            SearchText = string.Empty;
        }

        // =========================
        // GET SIZES
        // =========================
        private List<ProductSize> GetSizesForProduct(int productId)
        {
            var sizes = new List<ProductSize>();

            using var conn = new MySql.Data.MySqlClient.MySqlConnection(DbConfig.ConnectionString);
            conn.Open();

            string query = @"
                SELECT size_id, product_id, size_value, stock, sku
                FROM product_sizes
                WHERE product_id = @pid
            ";

            using var cmd = new MySql.Data.MySqlClient.MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@pid", productId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                sizes.Add(new ProductSize
                {
                    SizeId = reader.GetInt32("size_id"),
                    ProductId = reader.GetInt32("product_id"),
                    SizeValue = reader.GetString("size_value"),
                    Stock = reader.GetInt32("stock"),
                    Sku = reader["sku"]?.ToString()
                });
            }

            return sizes;
        }

        // =========================
        // CART OPERATIONS
        // =========================
        private void IncreaseQuantity(object parameter)
        {
            if (parameter is not Product product) return;

            var repo = new ProductRepository();
            var size = GetSizesForProduct(product.ProductId)
                .First(s => s.SizeValue == product.SelectedSize);

            int availableStock = repo.GetAvailableStock(product.ProductId, size.SizeId);

            if (product.Quantity + 1 > availableStock)
            {
                MessageBox.Show(
                    $"Stock limit reached. Available: {availableStock}",
                    "Out of Stock",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
                return;
            }

            product.Quantity++;

            OnPropertyChanged(nameof(Subtotal));
            OnPropertyChanged(nameof(Total));
        }

        private void DecreaseQuantity(object parameter)
        {
            if (parameter is not Product product) return;

            if (product.Quantity > 1)
                product.Quantity--;

            OnPropertyChanged(nameof(Subtotal));
            OnPropertyChanged(nameof(Total));
        }

        private void RemoveFromCart(object parameter)
        {
            if (parameter is not Product product) return;

            CartItems.Remove(product);
            OnPropertyChanged(nameof(Subtotal));
            OnPropertyChanged(nameof(Total));
        }

        // =========================
        // TOTALS
        // =========================
        public decimal Subtotal => CartItems.Sum(p => p.Price * p.Quantity);
        public decimal Total => Subtotal;

        // =========================
        // PROPERTY CHANGED
        // =========================
        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
