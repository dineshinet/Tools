namespace DevEnv.CommandLib.Attributes
{
    public enum TodoPriority
    {
        LOW,
        NORMAL,
        HIGH,
        CRITICAL
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public class TodoAttribute : Attribute
    {
        private readonly string? _expiryDate;

        /// <summary>
        /// Constructor with comment and optional parameters.
        /// </summary>
        /// <param name="comment">The TODO comment or description</param>
        /// <param name="expiryDate_dd_MM_yyyy">Optional expiry date in dd/MM/yyyy format</param>
        /// <param name="priority">Priority level for this TODO item</param>
        /// <param name="taskId">Optional task ID for project management integration</param>
        /// <param name="assigne">Optional assignee for this TODO item</param>
        public TodoAttribute(string comment, string? expiryDate_dd_MM_yyyy = null, TodoPriority priority = TodoPriority.NORMAL, string? taskId = null, string? assigne = null)
        {
            Comment = comment ?? throw new ArgumentNullException(nameof(comment));
            _expiryDate = expiryDate_dd_MM_yyyy;
            Priority = priority;
            TaskId = taskId;
            AssignedTo = assigne;
        }

        public string Comment { get; private set; }

        /// <summary>
        /// Gets the Task ID associated with this TODO (e.g., "TASK-456").
        /// Enables integration with various project management tools and SDLC systems.
        /// </summary>
        public string? TaskId { get; private set; }

        /// <summary>
        /// Gets the assignee for this TODO item.
        /// Can be username, email, or team identifier depending on SDLC tool integration.
        /// </summary>
        public string? AssignedTo { get; private set; }

        /// <summary>
        /// Gets the priority level for this TODO item.
        /// Supports standard priority levels: LOW, NORMAL, HIGH, CRITICAL.
        /// </summary>
        public TodoPriority Priority { get; private set; }

        /// <summary>
        /// Gets a value indicating whether this TODO has sprint tracking information.
        /// </summary>
        public bool HasSprintTracking => !string.IsNullOrEmpty(TaskId);

        public DateTime? ExpiryDate
        {
            get
            {
                if (!String.IsNullOrWhiteSpace(_expiryDate))
                {
                    DateTime result;
                    if (DateTime.TryParse(_expiryDate, out result)) return result;
                }
                return null;
            }
        }

        /// <summary>
        /// Gets a value indicating whether this TODO is expired.
        /// </summary>
        public bool IsExpired => ExpiryDate.HasValue && ExpiryDate.Value < DateTime.UtcNow;

        /// <summary>
        /// Gets a value indicating whether this TODO is expiring soon (within 7 days).
        /// </summary>
        public bool IsExpiringSoon => ExpiryDate.HasValue &&
            ExpiryDate.Value >= DateTime.UtcNow &&
            ExpiryDate.Value <= DateTime.UtcNow.AddDays(7);

        /// <summary>
        /// Gets the number of days until expiry (negative if expired).
        /// </summary>
        public int DaysUntilExpiry => ExpiryDate.HasValue
            ? (int)(ExpiryDate.Value - DateTime.UtcNow).TotalDays
            : int.MaxValue;
    }
}
