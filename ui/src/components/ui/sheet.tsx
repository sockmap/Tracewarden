import * as Dialog from "@radix-ui/react-dialog";
import { XIcon } from "@phosphor-icons/react";
import type { ReactNode } from "react";

interface SheetProps {
  open: boolean;
  title: string;
  description: string;
  onClose: () => void;
  children: ReactNode;
}

export function Sheet({ open, title, description, onClose, children }: SheetProps) {
  return (
    <Dialog.Root open={open} onOpenChange={(next) => !next && onClose()}>
      <Dialog.Portal>
        <Dialog.Overlay className="fixed inset-0 z-40 animate-fade-in bg-pine/55" />
        <Dialog.Content className="fixed inset-y-0 right-0 z-50 flex w-full max-w-2xl animate-sheet-in flex-col bg-surface text-ink shadow-2xl outline-none">
          <header className="flex items-start gap-4 border-b border-line px-5 py-4 sm:px-7">
            <div className="min-w-0 flex-1">
              <Dialog.Title className="text-xl font-bold wrap-anywhere">{title}</Dialog.Title>
              <Dialog.Description className="mt-0.5 text-sm wrap-anywhere text-muted">{description}</Dialog.Description>
            </div>
            <Dialog.Close
              aria-label="Close details"
              className="grid size-10 shrink-0 place-items-center rounded-lg text-muted hover:bg-sunken hover:text-ink"
            >
              <XIcon size={20} weight="duotone" />
            </Dialog.Close>
          </header>
          <div className="flex-1 space-y-7 overflow-y-auto px-5 py-6 sm:px-7">{children}</div>
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
