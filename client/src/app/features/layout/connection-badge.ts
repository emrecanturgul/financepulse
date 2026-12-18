import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { CONNECTION_TEXT } from '../../core/realtime/realtime.models';
import { formatLatency } from '../../core/realtime/realtime.logic';

/** Text plus icon, never colour alone; the latency sits in a tooltip that opens on hover and on keyboard focus. */
@Component({
  selector: 'app-connection-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="badge" [class]="state()" tabindex="0" aria-describedby="rt-latency">
      <span aria-hidden="true">{{ view().icon }}</span>
      {{ view().label }}
    </span>
    <span class="tip" id="rt-latency" role="tooltip">{{ tooltip() }}</span>
  `,
  styles: `
    :host {
      position: relative;
      display: inline-block;
    }
    .badge {
      display: inline-flex;
      gap: 0.35rem;
      padding: 0.15rem 0.6rem;
      border-radius: 1rem;
      border: 1px solid currentColor;
      font-size: 0.85rem;
      white-space: nowrap;
    }
    .connected {
      color: var(--ok);
      background: var(--ok-soft);
    }
    .connecting,
    .reconnecting {
      color: var(--warn);
      background: var(--warn-soft);
    }
    .disconnected {
      color: var(--danger);
      background: var(--danger-soft);
    }
    .tip {
      display: none;
      position: absolute;
      top: calc(100% + 0.35rem);
      right: 0;
      z-index: 20;
      padding: 0.4rem 0.6rem;
      background: var(--text);
      color: var(--surface);
      border-radius: 0.35rem;
      font-size: 0.8rem;
      white-space: nowrap;
    }
    .badge:hover + .tip,
    .badge:focus-visible + .tip {
      display: block;
    }
  `,
})
export class ConnectionBadge {
  private readonly realtime = inject(RealtimeService);

  protected readonly state = this.realtime.state;
  protected readonly view = computed(() => CONNECTION_TEXT[this.state()]);
  protected readonly tooltip = computed(() => {
    const stats = this.realtime.latency();
    if (!stats) return 'Gecikme: henüz ölçüm yok';
    return `Gecikme: son ${formatLatency(stats.latest)}, ortanca ${formatLatency(stats.median)} (son ${stats.count} mesaj)`;
  });
}
