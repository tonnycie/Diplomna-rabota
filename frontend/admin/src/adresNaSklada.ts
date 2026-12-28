/** „Склад“ с попълнено търсене. */
export function kamSklada(q: string): string {
  return `/sklad?${new URLSearchParams({ q }).toString()}`;
}

/** Същото, с отворени движения на този вариант. */
export function kamDvizheniyata(q: string, variantId: string): string {
  return `/sklad?${new URLSearchParams({ q, dvizheniya: variantId }).toString()}`;
}
