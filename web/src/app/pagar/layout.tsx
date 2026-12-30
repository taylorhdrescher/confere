import type { Metadata } from "next";

export const metadata: Metadata = { title: "Celular do cliente" };

export default function LayoutPagar({ children }: LayoutProps<"/pagar">) {
  return children;
}
