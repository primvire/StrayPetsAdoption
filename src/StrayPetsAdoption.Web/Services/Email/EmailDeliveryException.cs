namespace StrayPetsAdoption.Web.Services.Email;

public class EmailDeliveryException(string message, Exception innerException)
    : Exception(message, innerException);
