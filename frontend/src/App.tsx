import { useCallback, useEffect, useState } from 'react';
import { ApiError, checkout, listProducts } from './api';
import { ErpScenario, OrderResult, Product } from './types';

type Feedback =
  | { kind: 'success'; order: OrderResult }
  | { kind: 'error'; message: string; canRetry: boolean };

const USER_MESSAGES: Record<string, { message: string; canRetry: boolean }> = {
  VALIDATION_ERROR: { message: 'Verifique a quantidade informada.', canRetry: false },
  PRODUCT_NOT_FOUND: { message: 'Produto não encontrado.', canRetry: false },
  INSUFFICIENT_STOCK: { message: 'Estoque insuficiente para a quantidade solicitada.', canRetry: false },
  IDEMPOTENCY_CONFLICT: { message: 'Esta solicitação já foi usada com dados diferentes.', canRetry: false },
  ERP_TEMPORARY_FAILURE: {
    message: 'Serviço temporariamente indisponível. Você pode tentar novamente.',
    canRetry: true,
  },
  INTERNAL_ERROR: { message: 'Erro inesperado. Tente novamente.', canRetry: true },
};

interface Attempt {
  productId: string;
  quantity: number;
  idempotencyKey: string;
}

function formatPrice(priceInCents: number): string {
  return (priceInCents / 100).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
}

export function App() {
  const [products, setProducts] = useState<Product[]>([]);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [quantities, setQuantities] = useState<Record<string, number>>({});
  const [scenario, setScenario] = useState<ErpScenario>('success');
  const [processing, setProcessing] = useState(false);
  const [feedback, setFeedback] = useState<Feedback | null>(null);
  const [lastAttempt, setLastAttempt] = useState<Attempt | null>(null);

  const refreshProducts = useCallback(async () => {
    try {
      setProducts(await listProducts());
      setLoadError(null);
    } catch {
      setLoadError('Não foi possível carregar os produtos.');
    }
  }, []);

  useEffect(() => {
    refreshProducts();
  }, [refreshProducts]);

  const runAttempt = async (attempt: Attempt) => {
    setProcessing(true);
    setFeedback(null);
    try {
      const order = await checkout(attempt, scenario);
      setFeedback({ kind: 'success', order });
      setLastAttempt(null);
    } catch (error) {
      const code = error instanceof ApiError ? error.code : 'INTERNAL_ERROR';
      const mapped = USER_MESSAGES[code] ?? USER_MESSAGES.INTERNAL_ERROR;
      setFeedback({ kind: 'error', message: mapped.message, canRetry: mapped.canRetry });
      setLastAttempt(mapped.canRetry ? attempt : null);
    } finally {
      setProcessing(false);
      refreshProducts();
    }
  };

  const buy = (product: Product) => {
    const quantity = quantities[product.id] ?? 1;
    runAttempt({ productId: product.id, quantity, idempotencyKey: crypto.randomUUID() });
  };

  const retry = () => {
    if (lastAttempt) runAttempt(lastAttempt);
  };

  return (
    <main style={{ maxWidth: 640, margin: '2rem auto', fontFamily: 'system-ui, sans-serif' }}>
      <h1>CaseCellShop</h1>

      <label>
        Simulação do ERP:{' '}
        <select
          value={scenario}
          onChange={(e) => setScenario(e.target.value as ErpScenario)}
          disabled={processing}
        >
          <option value="success">Normal</option>
          <option value="slow">Lento</option>
          <option value="fail">Falha temporária</option>
        </select>
      </label>

      {loadError && <p role="alert">{loadError}</p>}

      {feedback?.kind === 'success' && (
        <p role="status" style={{ color: 'green' }}>
          Compra concluída! Pedido {feedback.order.orderId} —{' '}
          {formatPrice(feedback.order.totalPriceInCents)}
        </p>
      )}
      {feedback?.kind === 'error' && (
        <div role="alert" style={{ color: 'crimson' }}>
          <p>{feedback.message}</p>
          {feedback.canRetry && (
            <button onClick={retry} disabled={processing}>
              Tentar novamente
            </button>
          )}
        </div>
      )}

      <ul style={{ listStyle: 'none', padding: 0 }}>
        {products.map((product) => {
          const quantity = quantities[product.id] ?? 1;
          return (
            <li
              key={product.id}
              style={{ border: '1px solid #ccc', borderRadius: 8, padding: '1rem', margin: '1rem 0' }}
            >
              <strong>{product.name}</strong>
              <div>Preço: {formatPrice(product.priceInCents)}</div>
              <div>Estoque: {product.stock}</div>
              <div style={{ marginTop: '0.5rem', display: 'flex', gap: '0.5rem', alignItems: 'center' }}>
                <input
                  type="number"
                  min={1}
                  value={quantity}
                  disabled={processing}
                  onChange={(e) =>
                    setQuantities((prev) => ({
                      ...prev,
                      [product.id]: Math.max(1, Number(e.target.value) || 1),
                    }))
                  }
                  style={{ width: 64 }}
                  aria-label={`Quantidade de ${product.name}`}
                />
                <button onClick={() => buy(product)} disabled={processing || product.stock === 0}>
                  {processing ? 'Processando…' : 'Comprar'}
                </button>
              </div>
            </li>
          );
        })}
      </ul>
    </main>
  );
}
