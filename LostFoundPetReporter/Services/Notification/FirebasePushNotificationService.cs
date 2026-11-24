using FirebaseAdmin.Auth;
using FirebaseAdmin.Messaging;
using LostFoundPetReporter.CoreDb.Models;
using LostFoundPetReporter.Services;

namespace LostFoundPetReporter.API.Services.Notification
{
    public interface IPushNotificationService
    {
        Task SendMatchNotificationAsync(ICollection<ICollection<UserDevice>> userDevices, CancellationToken cancellationToken = default);
    }

    public class FirebasePushNotificationService : IPushNotificationService
    {
        private readonly IUserService _users;

        public FirebasePushNotificationService(IUserService users)
        {
            _users = users;
        }

        public async Task endMatchNotificationAsync(ICollection<ICollection<UserDevice>> userDevices, CancellationToken cancellationToken = default)
        {
            

            var userDevicesList = userDevices.ToList();

            foreach (List<UserDevice> devices in userDevicesList)
            {
                foreach (UserDevice device in devices)
                {

                    var message = new FirebaseAdmin.Messaging.Message
                    {
                        Token = device.Token,

                        Notification = new FirebaseAdmin.Messaging.Notification
                        {
                            Title = "Possible match found!",
                            Body  = "We found a possible match for your lost pet."
                        },

                        Data = new Dictionary<string, string>
                        {
                            ["type"] = "lost_report_match"
                        }
                    };

                    var response = await FirebaseMessaging.DefaultInstance.SendAsync(message, cancellationToken);



                    Console.WriteLine(
                        $"================ FCM SENT ================");


                    Console.WriteLine(
                        $"Token: {device.Token}");

                    Console.WriteLine(
                        $"FCM Message ID: {response}");

                    Console.WriteLine(
                        $"===========================================");
                }
            }



           
        }
    }
}