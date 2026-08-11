namespace CaseCellShop.Core.Domain.Errors
{
    public abstract class AppError : Exception
    {
        protected AppError(string? message = null) : base(message) { }

        public abstract int StatusCode { get; }
        public abstract string Code { get; }
    }

    public class ValidationError : AppError
    {
        public ValidationError(string message) : base(message) { }

        public override int StatusCode
        {
            get { return 400; }
        }

        public override string Code
        {
            get { return "VALIDATION_ERROR"; }
        }
    }

    public class ProductNotFoundError : AppError
    {
        public ProductNotFoundError(string productId) : base($"Product not found: {productId}") { }

        public override int StatusCode
        {
            get { return 400; }
        }

        public override string Code
        {
            get { return "PRODUCT_NOT_FOUND"; }
        }
    }

    public class InsufficientStockError : AppError
    {
        public InsufficientStockError(string productId) : base($"Insufficient stock for product: {productId}") { }

        public override int StatusCode
        {
            get { return 409; }
        }

        public override string Code
        {
            get { return "INSUFFICIENT_STOCK"; }
        }
    }

    public class IdempotencyConflictError : AppError
    {
        public IdempotencyConflictError()
            : base("idempotencyKey was already used with a different payload") { }

        public override int StatusCode
        {
            get { return 409; }
        }

        public override string Code
        {
            get { return "IDEMPOTENCY_CONFLICT"; }
        }
    }

    public class ErpTemporaryError : AppError
    {
        public ErpTemporaryError() : base("ERP is temporarily unavailable") { }

        public override int StatusCode
        {
            get { return 503; }
        }

        public override string Code
        {
            get { return "ERP_TEMPORARY_FAILURE"; }
        }
    }
}
