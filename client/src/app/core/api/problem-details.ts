import { HttpErrorResponse } from '@angular/common/http';
import { AbstractControl, FormGroup } from '@angular/forms';

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

const GENERIC_MESSAGE = 'Bir sorun oluştu. Lütfen biraz sonra tekrar deneyin.';

/** Puts per-field messages on the matching controls and returns the page-level message, if any. */
export function applyProblemDetails(form: FormGroup, error: unknown): string | null {
  if (!(error instanceof HttpErrorResponse)) return GENERIC_MESSAGE;
  if (error.status === 0) return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.';

  const problem = (error.error ?? {}) as ProblemDetails;
  const fieldErrors = Object.entries(problem.errors ?? {});
  let unmatched = false;

  for (const [key, messages] of fieldErrors) {
    // API keys are PascalCase ("Email"); control names are camelCase.
    const control: AbstractControl | null = form.get(key.charAt(0).toLowerCase() + key.slice(1));
    if (control) {
      control.setErrors({ server: messages.join(' ') });
      control.markAsTouched();
    } else {
      unmatched = true;
    }
  }

  if (fieldErrors.length > 0 && !unmatched) return null;
  return problem.detail ?? problem.title ?? GENERIC_MESSAGE;
}

/** Page-level text for errors without a form (delete, list): the server's Turkish detail when there is one. */
export function problemMessage(error: unknown, fallback = GENERIC_MESSAGE): string {
  if (!(error instanceof HttpErrorResponse)) return fallback;
  if (error.status === 0) return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.';
  const problem = (error.error ?? {}) as ProblemDetails;
  return problem.detail ?? problem.title ?? fallback;
}
