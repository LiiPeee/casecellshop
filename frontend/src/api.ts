import { ErpScenario, OrderResult, Product } from './types';

export class ApiError extends Error {
  constructor(
    public readonly code: string,
    message: string,
  ) {
    super(message);
  }
}

async function parseError(res: Response): Promise<ApiError> {
  try {
    const body = await res.json();
    return new ApiError(body.error?.code ?? 'INTERNAL_ERROR', body.error?.message ?? 'Erro');
  } catch {
    return new ApiError('INTERNAL_ERROR', 'Erro inesperado');
  }
}

export async function listProducts(): Promise<Product[]> {
  const res = await fetch('/products');
  if (!res.ok) throw await parseError(res);
  const body = await res.json();
  return body.data;
}

export async function checkout(
  input: { productId: string; quantity: number; idempotencyKey: string },
  scenario: ErpScenario,
): Promise<OrderResult> {
  const res = await fetch('/checkout', {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      'x-erp-simulation': scenario,
    },
    body: JSON.stringify(input),
  });
  if (!res.ok) throw await parseError(res);
  const body = await res.json();
  return body.data;
}
