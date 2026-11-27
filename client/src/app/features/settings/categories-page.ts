import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  CATEGORY_TYPE_LABELS,
  CategoriesApi,
  Category,
  CategoryType,
} from '../../core/api/categories-api.service';
import { applyProblemDetails, problemMessage } from '../../core/api/problem-details';
import { AuthService } from '../../core/auth/auth.service';
import { FieldError } from '../../shared/field-error/field-error';

@Component({
  selector: 'app-categories-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldError],
  templateUrl: './categories-page.html',
  styleUrl: './categories-page.scss',
})
export class CategoriesPage implements OnInit {
  private readonly api = inject(CategoriesApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly typeLabels = CATEGORY_TYPE_LABELS;
  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly categories = signal<Category[]>([]);
  protected readonly groups = computed(() =>
    (['Income', 'Expense'] as CategoryType[]).map((type) => ({
      type,
      items: this.categories().filter((c) => c.type === type),
    })),
  );

  protected readonly message = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly addForm = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    type: ['Expense' as CategoryType, Validators.required],
  });
  protected readonly addBusy = signal(false);

  protected readonly renameForm = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
  });
  protected readonly renamingId = signal<string | null>(null);
  protected readonly confirmingId = signal<string | null>(null);
  protected readonly busyId = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    this.api
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          this.categories.set(list);
          this.state.set('ready');
        },
        error: () => this.state.set('error'),
      });
  }

  protected add(): void {
    if (this.addForm.invalid) {
      this.addForm.markAllAsTouched();
      return;
    }
    this.addBusy.set(true);
    this.clearMessages();
    const request = this.addForm.getRawValue();
    this.api.create({ name: request.name.trim(), type: request.type }).subscribe({
      next: (created) => {
        this.addBusy.set(false);
        this.categories.update((list) => this.sorted([...list, created]));
        this.notice.set(`"${created.name}" kategorisi eklendi.`);
        this.addForm.reset({ name: '', type: request.type });
      },
      error: (error: unknown) => {
        this.addBusy.set(false);
        // A 409 (name exists) has no field map, so it shows as the page message.
        this.message.set(applyProblemDetails(this.addForm, error));
      },
    });
  }

  protected startRename(category: Category): void {
    this.clearMessages();
    this.confirmingId.set(null);
    this.renameForm.reset({ name: category.name });
    this.renamingId.set(category.id);
  }

  protected cancelRename(): void {
    this.renamingId.set(null);
  }

  protected saveRename(category: Category): void {
    if (this.renameForm.invalid) {
      this.renameForm.markAllAsTouched();
      return;
    }
    const name = this.renameForm.getRawValue().name.trim();
    if (name === category.name) {
      this.renamingId.set(null);
      return;
    }
    this.busyId.set(category.id);
    this.message.set(null);
    this.api.rename(category.id, name).subscribe({
      next: (updated) => {
        this.busyId.set(null);
        this.renamingId.set(null);
        this.categories.update((list) => this.sorted(list.map((c) => (c.id === updated.id ? updated : c))));
        this.notice.set('Kategori adı güncellendi.');
      },
      error: (error: unknown) => {
        this.busyId.set(null);
        this.message.set(applyProblemDetails(this.renameForm, error));
      },
    });
  }

  protected askDelete(category: Category): void {
    this.clearMessages();
    this.renamingId.set(null);
    this.confirmingId.set(category.id);
  }

  protected cancelDelete(): void {
    this.confirmingId.set(null);
  }

  protected confirmDelete(category: Category): void {
    this.busyId.set(category.id);
    this.message.set(null);
    this.api.delete(category.id).subscribe({
      next: () => {
        this.busyId.set(null);
        this.confirmingId.set(null);
        this.categories.update((list) => list.filter((c) => c.id !== category.id));
        this.notice.set(`"${category.name}" kategorisi silindi.`);
      },
      error: (error: unknown) => {
        this.busyId.set(null);
        this.confirmingId.set(null);
        // 409: the category still has transactions; the server's Turkish text says so.
        this.message.set(problemMessage(error, 'Kategori silinemedi.'));
      },
    });
  }

  private clearMessages(): void {
    this.message.set(null);
    this.notice.set(null);
  }

  /** Same order as the API: by type, then name (Turkish collation). */
  private sorted(list: Category[]): Category[] {
    return [...list].sort((a, b) => a.type.localeCompare(b.type) || a.name.localeCompare(b.name, 'tr-TR'));
  }
}
