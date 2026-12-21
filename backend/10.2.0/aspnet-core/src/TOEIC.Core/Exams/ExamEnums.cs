namespace TOEIC.Exams;

public enum ExamStatus : byte
{
    Draft = 0,
    Published = 1,
    Closed = 2
}

public enum AttemptStatus : byte
{
    InProgress = 0,
    Submitted = 1,
    AutoSubmitted = 2
}
