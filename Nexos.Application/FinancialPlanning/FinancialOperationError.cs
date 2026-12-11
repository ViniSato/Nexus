namespace Nexos.Application.FinancialPlanning;

public enum FinancialOperationError
{
    NotFound,
    InvalidDate,
    InvalidRecurrence,
    InvalidProjectionPeriod,
    InvalidReportFilter,
    InvalidOccurrenceDate,
    DuplicateOccurrence,
    IncomeHasRealizations,
    InvalidCategory,
    InvalidOwner,
    InvalidAllocations,
    SettledSchedule,
    DuplicateCategory,
    PredefinedCategory,
    CategoryInUse
}
