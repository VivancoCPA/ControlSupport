import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCheck } from '@ng-icons/lucide';
import { HlmButton } from '@spartan-ng/helm/button';
import { ToastService } from '../../../core/avisos/toast.service';
import { SessionContext } from '../../../core/auth/auth.api';
import { safeReturnUrl } from '../../../core/auth/auth.guards';
import { AuthStore } from '../../../core/auth/auth.store';
import { AuthLayoutComponent } from '../components/auth-layout.component';

interface CompanyGroup {
  empresaId: string;
  empresaNombre: string;
  contexts: SessionContext[];
}

/** Elegir la empresa y la sede de trabajo (RF-SEG-03; HU-SEG-03): sedes agrupadas por empresa. */
@Component({
  selector: 'app-elegir-contexto-page',
  imports: [TranslocoPipe, NgIcon, HlmButton, AuthLayoutComponent],
  viewProviders: [provideIcons({ lucideCheck })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-auth-layout>
      <h1 class="text-xl font-medium text-foreground">{{ 'auth.context.title' | transloco }}</h1>
      <p class="mt-1 text-muted-foreground">{{ 'auth.context.description' | transloco }}</p>
      <div class="mt-6 flex flex-col gap-5">
        @for (group of groups(); track group.empresaId) {
          <section [attr.aria-label]="group.empresaNombre">
            <h2 class="mb-2 text-sm font-medium text-foreground">{{ group.empresaNombre }}</h2>
            <ul class="flex flex-col gap-2">
              @for (context of group.contexts; track context.locationId) {
                <li>
                  <button
                    hlmBtn
                    type="button"
                    variant="outline"
                    class="w-full justify-between"
                    [disabled]="submitting()"
                    [attr.aria-current]="isActive(context) ? 'true' : null"
                    (click)="choose(context)"
                  >
                    <span class="truncate">{{ context.locationNombre }}</span>
                    @if (isActive(context)) {
                      <ng-icon name="lucideCheck" class="text-primary" />
                    }
                  </button>
                </li>
              }
            </ul>
          </section>
        }
      </div>
    </app-auth-layout>
  `,
})
export class ElegirContextoPage {
  private readonly authStore = inject(AuthStore);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly returnUrl = inject(ActivatedRoute).snapshot.queryParamMap.get('returnUrl');

  protected readonly submitting = signal(false);
  protected readonly groups = computed<CompanyGroup[]>(() => {
    const groups = new Map<string, CompanyGroup>();
    for (const context of this.authStore.contexts()) {
      const group = groups.get(context.empresaId) ?? {
        empresaId: context.empresaId,
        empresaNombre: context.empresaNombre,
        contexts: [],
      };
      group.contexts.push(context);
      groups.set(context.empresaId, group);
    }
    return [...groups.values()];
  });

  protected isActive(context: SessionContext): boolean {
    const active = this.authStore.activeContext();
    return active?.empresaId === context.empresaId && active.locationId === context.locationId;
  }

  protected async choose(context: SessionContext): Promise<void> {
    this.submitting.set(true);
    try {
      await this.authStore.changeContext(context.empresaId, context.locationId);
      this.toastService.success('auth.context.changed', {
        params: { empresa: context.empresaNombre, sede: context.locationNombre },
      });
      await this.router.navigateByUrl(safeReturnUrl(this.returnUrl));
    } catch {
      // El interceptor de errores ya mostró el aviso.
    } finally {
      this.submitting.set(false);
    }
  }
}
