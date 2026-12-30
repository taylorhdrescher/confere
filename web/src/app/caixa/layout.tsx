import type { Metadata } from "next";
import { AreaLogada } from "@/components/area-logada";

export const metadata: Metadata = { title: "Caixa" };

export default function LayoutCaixa({ children }: LayoutProps<"/caixa">) {
  return (
    <div className="min-h-dvh bg-noite text-papel">
      <AreaLogada escuro>{children}</AreaLogada>
    </div>
  );
}
