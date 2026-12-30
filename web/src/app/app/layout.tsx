import type { Metadata } from "next";
import { AreaLogada } from "@/components/area-logada";
import { Casca } from "@/components/casca";

export const metadata: Metadata = { title: "Painel" };

export default function LayoutApp({ children }: LayoutProps<"/app">) {
  return (
    <AreaLogada>
      <Casca>{children}</Casca>
    </AreaLogada>
  );
}
