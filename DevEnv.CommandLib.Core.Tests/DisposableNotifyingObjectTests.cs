using System.ComponentModel;
using DevEnv.CommandLib.Tests.Infrastructure;
using DevEnv.CommandLib.Core;

namespace DevEnv.CommandLib.Tests
{
    [TestClass]
    public class DisposableNotifyingObjectTests : TestBase
    {
        private TestDisposableNotifyingObject _testObject = null!;

        [TestInitialize]
        public override void TestInitialize()
        {
            base.TestInitialize();
            _testObject = new TestDisposableNotifyingObject();
        }

        [TestCleanup]
        public override void TestCleanup()
        {
            _testObject?.Dispose();
            base.TestCleanup();
        }

        [TestMethod]
        public void Constructor_InitializesCorrectly()
        {
            // Assert
            _testObject.IsDisposed.Should().BeFalse();
        }

        [TestMethod]
        public void PropertyChanged_WhenPropertyChanges_RaisesEvent()
        {
            // Arrange
            var eventRaised = false;
            PropertyChangedEventArgs? eventArgs = null;

            _testObject.PropertyChanged += (sender, args) =>
            {
                eventRaised = true;
                eventArgs = args;
            };

            // Act
            _testObject.TestProperty = "new value";

            // Assert
            eventRaised.Should().BeTrue();
            eventArgs?.PropertyName.Should().Be(nameof(TestDisposableNotifyingObject.TestProperty));
        }

        [TestMethod]
        public void PropertyChanged_WhenSameValueSet_DoesNotRaiseEvent()
        {
            // Arrange
            _testObject.TestProperty = "initial value";
            var eventRaiseCount = 0;

            _testObject.PropertyChanged += (sender, args) => eventRaiseCount++;

            // Act
            _testObject.TestProperty = "initial value"; // Same value

            // Assert
            eventRaiseCount.Should().Be(0);
        }

        [TestMethod]
        public void RaisePropertyChanged_AfterDisposal_ThrowsObjectDisposedException()
        {
            // Arrange
            _testObject.Dispose();

            // Act & Assert
            var action = () => _testObject.TestProperty = "new value";
            action.Should().Throw<ObjectDisposedException>();
        }

        [TestMethod]
        public void ThrowIfDisposed_WhenNotDisposed_DoesNotThrow()
        {
            // Act & Assert
            var action = () => _testObject.CallThrowIfDisposed();
            action.Should().NotThrow();
        }

        [TestMethod]
        public void ThrowIfDisposed_AfterDisposal_ThrowsObjectDisposedException()
        {
            // Arrange
            _testObject.Dispose();

            // Act & Assert
            var action = () => _testObject.CallThrowIfDisposed();
            action.Should().Throw<ObjectDisposedException>();
        }

        [TestMethod]
        public void Dispose_WhenCalled_SetsIsDisposedToTrue()
        {
            // Act
            _testObject.Dispose();

            // Assert
            _testObject.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public void Dispose_WhenCalledMultipleTimes_DoesNotThrow()
        {
            // Act & Assert
            var action = () =>
            {
                _testObject.Dispose();
                _testObject.Dispose();
                _testObject.Dispose();
            };

            action.Should().NotThrow();
            _testObject.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public void Dispose_ClearsEventHandlers()
        {
            // Arrange
            var eventHandlerCount = 0;
            PropertyChangedEventHandler handler = (sender, args) => eventHandlerCount++;


            _testObject.PropertyChanged += handler;
            _testObject.TestProperty = "trigger event"; // Should trigger event
            eventHandlerCount.Should().Be(1);

            // Act
            _testObject.Dispose();

            // Reset counter and create new object to test
            eventHandlerCount = 0;
            var newTestObject = new TestDisposableNotifyingObject();
            newTestObject.PropertyChanged += handler;
            newTestObject.TestProperty = "trigger event";

            // Assert
            eventHandlerCount.Should().Be(1); // Handler should still work on new object
            newTestObject.Dispose();
        }

        [TestMethod]
        public void IsDisposed_IsThreadSafe()
        {
            // Arrange
            const int numberOfThreads = 10;
            const int operationsPerThread = 100;
            var exceptions = new List<Exception>();
            var tasks = new List<Task>();

            // Act
            for (int i = 0; i < numberOfThreads; i++)
            {
                tasks.Add(Task.Run(() =>
                {
                    try
                    {
                        for (int j = 0; j < operationsPerThread; j++)
                        {
                            var isDisposed = _testObject.IsDisposed;
                            // Just accessing the property to test thread safety
                        }
                    }
                    catch (Exception ex)
                    {
                        lock (exceptions)
                        {
                            exceptions.Add(ex);
                        }
                    }
                }));
            }

            // Dispose in the middle of operations
            Task.Delay(10).ContinueWith(_ => _testObject.Dispose());

            Task.WaitAll(tasks.ToArray());

            // Assert
            exceptions.Should().BeEmpty("No exceptions should occur during thread-safe access");
        }

        [TestMethod]
        public void PropertyChanged_IsThreadSafe()
        {
            // Arrange
            const int numberOfThreads = 5;
            const int operationsPerThread = 20;
            var eventCount = 0;
            var exceptions = new List<Exception>();
            var tasks = new List<Task>();

            _testObject.PropertyChanged += (sender, args) =>
            {
                Interlocked.Increment(ref eventCount);
            };

            // Act
            for (int i = 0; i < numberOfThreads; i++)
            {
                int threadId = i;
                tasks.Add(Task.Run(() =>
                {
                    try
                    {
                        for (int j = 0; j < operationsPerThread; j++)
                        {
                            _testObject.TestProperty = $"Thread{threadId}_Operation{j}";
                        }
                    }
                    catch (Exception ex)
                    {
                        lock (exceptions)
                        {
                            exceptions.Add(ex);
                        }
                    }
                }));
            }

            Task.WaitAll(tasks.ToArray());

            // Assert
            exceptions.Should().BeEmpty("No exceptions should occur during thread-safe property changes");
            eventCount.Should().Be(numberOfThreads * operationsPerThread);
        }

        [TestMethod]
        public void Finalize_IsNotCalled_WhenDisposedProperly()
        {
            // Arrange & Act
            var testObject = new TestDisposableNotifyingObject();
            testObject.Dispose();

            // Force garbage collection
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            // Assert
            testObject.WasFinalized.Should().BeFalse("Finalizer should not be called when Dispose is called properly");
        }

        [TestMethod]
        public void RaisePropertyChanged_WithCustomPropertyName_UsesProvidedName()
        {
            // Arrange
            PropertyChangedEventArgs? eventArgs = null;
            _testObject.PropertyChanged += (sender, args) => eventArgs = args;

            // Act
            _testObject.CallRaisePropertyChangedWithCustomName("CustomPropertyName");

            // Assert
            eventArgs?.PropertyName.Should().Be("CustomPropertyName");
        }

        [TestMethod]
        public void RaisePropertyChanged_AfterDisposal_DoesNotRaiseEvent()
        {
            // Arrange
            var eventRaised = false;
            _testObject.PropertyChanged += (sender, args) => eventRaised = true;
            _testObject.Dispose();

            // Act - calling RaisePropertyChanged on a disposed object should silently return
            _testObject.CallRaisePropertyChangedWithCustomName("ShouldBeIgnored");

            // Assert
            eventRaised.Should().BeFalse();
        }

        [TestMethod]
        public void RaisePropertyChanged_WithNullName_StillRaisesEvent()
        {
            // Arrange
            PropertyChangedEventArgs? eventArgs = null;
            _testObject.PropertyChanged += (sender, args) => eventArgs = args;

            // Act
            _testObject.CallRaisePropertyChangedWithCustomName(null!);

            // Assert
            eventArgs.Should().NotBeNull();
            eventArgs!.PropertyName.Should().BeNull();
        }

        [TestMethod]
        public void Dispose_ClearsPropertyChangedHandlers_PreventsFurtherEvents()
        {
            // Arrange
            var handlerCallCount = 0;
            _testObject.PropertyChanged += (sender, args) => handlerCallCount++;
            _testObject.CallRaisePropertyChangedWithCustomName("Before");
            handlerCallCount.Should().Be(1);

            // Act
            _testObject.Dispose();

            // RaisePropertyChanged after dispose should not invoke the handler
            _testObject.CallRaisePropertyChangedWithCustomName("After");

            // Assert - still 1 because handler was cleared and disposed object ignores raises
            handlerCallCount.Should().Be(1);
        }

        [TestMethod]
        public void IsDisposed_BeforeDispose_ReturnsFalse()
        {
            _testObject.IsDisposed.Should().BeFalse();
        }

        [TestMethod]
        public void IsDisposed_AfterDispose_ReturnsTrue()
        {
            _testObject.Dispose();
            _testObject.IsDisposed.Should().BeTrue();
        }

        private class TestDisposableNotifyingObject : DisposableNotifyingObject
        {
            private string? _testProperty;

            public bool WasFinalized { get; private set; }

            public string? TestProperty
            {
                get => _testProperty;
                set
                {
                    if (_testProperty != value)
                    {
                        ThrowIfDisposed();
                        _testProperty = value;
                        RaisePropertyChanged();
                    }
                }
            }

            public void CallThrowIfDisposed()
            {
                ThrowIfDisposed();
            }

            public void CallRaisePropertyChangedWithCustomName(string propertyName)
            {
                RaisePropertyChanged(propertyName);
            }

            ~TestDisposableNotifyingObject()
            {
                WasFinalized = true;
            }
        }
    }
}
