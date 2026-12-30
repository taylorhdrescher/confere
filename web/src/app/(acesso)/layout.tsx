import { Logo } from "@/components/logo";

export default function LayoutAcesso({ children }: LayoutProps<"/">) {
  return (
    <div className="grid min-h-dvh lg:grid-cols-[1fr_minmax(0,560px)]">
      <aside className="relative hidden overflow-hidden bg-noite text-papel lg:block">
        <div className="relative flex h-full flex-col justify-between p-12">
          <Logo claro />
          <div>
            <p className="font-display text-7xl font-extrabold leading-[0.92] tracking-tight">
              Entregou
              <br />
              porque <span className="text-sinal">caiu.</span>
            </p>
            <p className="mt-6 max-w-md text-papel/60">Não porque o cliente mostrou uma tela. O Confere só diz “pode entregar” quando o banco da loja avisa que o dinheiro entrou.</p>
          </div>
          <p className="font-mono text-xs text-papel/30">E99999999 · 202701151732 · ********</p>
        </div>
      </aside>
      <main className="flex flex-col px-5 py-8 sm:px-10">
        <div className="lg:hidden">
          <Logo />
        </div>
        <div className="mx-auto flex w-full max-w-md flex-1 flex-col justify-center py-10">{children}</div>
      </main>
    </div>
  );
}
