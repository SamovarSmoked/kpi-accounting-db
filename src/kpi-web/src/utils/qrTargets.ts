import type { QrLabelTarget } from "../components/QrLabelModal";
import type { Employee, Pallet, Product } from "../types/kpi";

export function buildEmployeeQrTarget(employee: Employee): QrLabelTarget {
  const payload = employee.qrToken || employee.badgeCode;
  return {
    kind: "employee",
    id: employee.id,
    title: employee.fullName,
    subtitle: `${employee.badgeCode} · ${employee.roleTitle}`,
    qrPayload: payload,
    filename: `badge-${employee.badgeCode.toLowerCase()}.tspl`
  };
}

export function buildPalletQrTarget(pallet: Pallet, products: Product[]): QrLabelTarget {
  const product = products.find((item) => item.id === pallet.productId);
  return {
    kind: "pallet",
    id: pallet.id,
    title: pallet.qrCode,
    subtitle: product ? `${product.sku} · ${pallet.plannedQty} шт.` : `${pallet.plannedQty} шт.`,
    qrPayload: pallet.qrCode,
    filename: `pallet-${pallet.qrCode.toLowerCase()}.tspl`
  };
}
