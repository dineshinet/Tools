using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DevEnv.CommandLib.Core
{
    /// <summary>
    /// Base class that implements both INotifyPropertyChanged and IDisposable patterns.
    /// Provides a foundation for objects that need property change notification and proper cleanup.
    /// Uses Interlocked operations for lock-free thread-safe disposal state management.
    /// </summary>
    public class DisposableNotifyingObject : INotifyPropertyChanged, IDisposable
    {
        // 0 = not disposed, 1 = disposed — uses Interlocked for lock-free thread safety
        private int _disposedState;

        /// <summary>
        /// Occurs when a property value changes.
        /// </summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>
        /// Gets a value indicating whether this instance has been disposed.
        /// </summary>
        public bool IsDisposed => Interlocked.CompareExchange(ref _disposedState, 0, 0) == 1;

        /// <summary>
        /// Raises the PropertyChanged event in a thread-safe manner.
        /// </summary>
        /// <param name="name">The name of the property that changed. This is automatically provided when called from a property setter.</param>
        protected virtual void RaisePropertyChanged([CallerMemberName] string? name = null)
        {
            if (IsDisposed)
                return; // Don't throw during disposal, just ignore

            // Capture handler before invoking to avoid race conditions
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        /// <summary>
        /// Throws an ObjectDisposedException if this instance has been disposed.
        /// </summary>
        /// <exception cref="ObjectDisposedException">Thrown when the object has been disposed.</exception>
        protected void ThrowIfDisposed()
        {
            if (IsDisposed)
                throw new ObjectDisposedException(GetType().FullName);
        }

        /// <summary>
        /// Releases the unmanaged resources used by the DisposableNotifyingObject and optionally releases the managed resources.
        /// Uses Interlocked.Exchange to guarantee exactly-once disposal semantics without locking.
        /// </summary>
        /// <param name="disposing">true to release both managed and unmanaged resources; false to release only unmanaged resources.</param>
        protected virtual void Dispose(bool disposing)
        {
            // Atomically set to disposed — only the first caller proceeds
            if (Interlocked.Exchange(ref _disposedState, 1) == 0)
            {
                if (disposing)
                {
                    // Clear event handlers to prevent memory leaks
                    PropertyChanged = null;
                }
            }
        }

        /// <summary>
        /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
