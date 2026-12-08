import { Component, type ErrorInfo, type ReactNode } from "react";
export class ErrorBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
    state = { failed: false };
    static getDerivedStateFromError() {
        return { failed: true };
    }
    componentDidCatch(_error: Error, _info: ErrorInfo) {
        /* Keep the shell recoverable after render failures. */
    }
    render() {
        return this.state.failed ? (
            <main className="auth-page">
                <div className="auth-card">
                    <h1>Something went wrong</h1>
                    <p className="card-note">Reload this page to try again.</p>
                    <button className="btn btn-primary" onClick={() => window.location.reload()}>
                        Reload
                    </button>
                </div>
            </main>
        ) : (
            this.props.children
        );
    }
}
