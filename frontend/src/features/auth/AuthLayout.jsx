import { Icon } from '../../shared/components/Icon';

// Heights of the bars, in percent, drawn like the waveform of a call.
const wave = [14, 22, 38, 30, 54, 72, 46, 88, 62, 100, 74, 52, 84, 40, 60, 34, 48, 26, 64, 82, 56, 92, 44, 68, 36, 50, 24, 32, 18, 12];

/** The brand panel beside the sign-in and register forms. On small screens it becomes a band above them. */
export function AuthLayout({ children }) {
  return (
    <div className="auth-page">
      <div className="auth-brand">
        <p className="brand">
          <Icon name="headset" />
          Call Center
        </p>
        <div className="wave" aria-hidden="true">
          {wave.map((height, index) => (
            <i key={index} style={{ height: `${height}%`, animationDelay: `${index * -130}ms` }} />
          ))}
        </div>
        <div className="auth-pitch">
          <p className="auth-headline">Every call, followed through.</p>
          <p>Raise a ticket, see who is handling it, and follow it until it is resolved.</p>
        </div>
      </div>
      <main className="auth-main">{children}</main>
    </div>
  );
}
