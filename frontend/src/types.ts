export interface Product {
  id: string;
  name: string;
  priceInCents: number;
  stock: number;
}

export interface OrderResult {
  orderId: string;
  productId: string;
  quantity: number;
  totalPriceInCents: number;
  status: string;
  idempotencyKey: string;
}

export type ErpScenario = 'success' | 'slow' | 'fail';
