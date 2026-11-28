import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService } from './toast.service';

/** One host per app shell; the live region stays in the DOM so screen readers announce new toasts. */
@Component({
  selector: 'app-toast-host',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="host" role="status" aria-live="polite">
      @for (toast of toasts.toasts(); track toast.id) {
        <div class="toast">
          <span class="text">{{ toast.message }}</span>
          <button class="close" type="button" aria-label="Bildirimi kapat" (click)="toasts.dismiss(toast.id)">
            <span aria-hidden="true">×</span>
          </button>
        </div>
      }
    </div>
  `,
  styles: `
    .host {
      position: fixed;
      right: 1rem;
      bottom: 1rem;
      z-index: 50;
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      max-width: min(24rem, calc(100vw - 2rem));
    }
    .toast {
      display: flex;
      align-items: flex-start;
      gap: 0.75rem;
      padding: 0.75rem 1rem;
      background: var(--warn-soft);
      color: var(--warn);
      border: 1px solid var(--warn);
      border-radius: 0.5rem;
      box-shadow: 0 4px 14px rgb(0 0 0 / 15%);
    }
    .text {
      flex: 1;
      font-weight: 600;
    }
    .close {
      background: none;
      border: 0;
      color: inherit;
      font-size: 1.25rem;
      line-height: 1;
      cursor: pointer;
      padding: 0 0.25rem;
    }
  `,
})
export class ToastHost {
  protected readonly toasts = inject(ToastService);
}
