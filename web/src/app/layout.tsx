import type { Metadata, Viewport } from "next";
import { Bricolage_Grotesque, Geist, Geist_Mono } from "next/font/google";
import { MotionProvider } from "@/components/motion-provider";
import { Avisos } from "@/components/ui";
import "./globals.css";

const geist = Geist({ variable: "--font-geist-sans", subsets: ["latin"] });
const geistMono = Geist_Mono({ variable: "--font-geist-mono", subsets: ["latin"] });
const bricolage = Bricolage_Grotesque({ variable: "--font-bricolage", subsets: ["latin"] });

export const metadata: Metadata = {
  title: { default: "Confere · o Pix caiu de verdade?", template: "%s · Confere" },
  description:
    "O caixa vê na hora se o Pix entrou na conta, sem acesso ao banco. Barra comprovante falso, devolve só pela própria transação e organiza a defesa no MED com o prazo de 80 dias.",
};

export const viewport: Viewport = { themeColor: "#f5f4ee", width: "device-width", initialScale: 1 };

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="pt-BR" className={`${geist.variable} ${geistMono.variable} ${bricolage.variable} h-full antialiased`}>
      <body className="grao min-h-full">
        <MotionProvider>
          <Avisos>{children}</Avisos>
        </MotionProvider>
      </body>
    </html>
  );
}
