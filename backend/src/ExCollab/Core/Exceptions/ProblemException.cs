namespace ExCollab.Core.Exceptions;

public class ProblemException : Exception
{
    public ProblemException(HttpStatusCode statusCode, string message) : base(message)
    {
        Data[PROBLEM_CODE] = statusCode;
    }

    public ProblemException(
        HttpStatusCode statusCode,
        string message,
        IDictionary<string, List<string>> errors) : base(message)
    {
        Data[PROBLEM_CODE] = statusCode;

        Data[PROBLEM_BAD_REQUEST] = errors;
    }
}
