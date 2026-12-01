using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using Moq;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Messages;
using SmartStore.Core.Email;
using SmartStore.Core.Plugins;
using SmartStore.Services.Configuration;
using SmartStore.Services.Media;
using SmartStore.Services.Media.Storage;
using SmartStore.Services.Messages;
using SmartStore.Services.Tests.Configuration;
using SmartStore.Utilities;

namespace SmartStore.Services.Tests.Messages
{
    [TestFixture]
    public class QueuedEmailServiceTests : ServiceTest
    {
        IRepository<QueuedEmail> _qeRepository;
        IRepository<QueuedEmailAttachment> _qeaRepository;
        IEmailSender _emailSender;
        ICommonServices _services;
        QueuedEmailService _queuedEmailService;
        ISettingService _settingService;
        IMediaService _mediaService;
        Provider<IMediaStorageProvider> _mediaStorageProvider;

        [SetUp]
        public new void SetUp()
        {
            _qeRepository = new Mock<IRepository<QueuedEmail>>().Object;
            _qeaRepository = new Mock<IRepository<QueuedEmailAttachment>>().Object;
            _emailSender = new Mock<IEmailSender>().Object;
            _services = new Mock<ICommonServices>().Object;
            _mediaService = new Mock<IMediaService>().Object;
            _mediaStorageProvider = ProviderManager.GetProvider<IMediaStorageProvider>(DatabaseMediaStorageProvider.SystemName);

            _settingService = new ConfigFileSettingService(null, null);
            Mock.Get(_services).Setup(x => x.Settings).Returns(_settingService);
            Mock.Get(_services).Setup(x => x.MediaService).Returns(_mediaService);

            _queuedEmailService = new QueuedEmailService(_qeRepository, _qeaRepository, _emailSender, _services);
        }

        [Test]
        public void Can_convert_email()
        {
            var qe = new QueuedEmail
            {
                Bcc = "bcc1@mail.com;bcc2@mail.com",
                Body = "Body",
                CC = "cc1@mail.com;cc2@mail.com",
                CreatedOnUtc = DateTime.UtcNow,
                From = "FromName <from@mail.com>",
                Priority = 10,
                ReplyTo = "ReplyToName <replyto@mail.com>",
                Subject = "Subject",
                To = "ToName <to@mail.com>"
            };

            // load attachment file resource and save as file
            var asm = typeof(QueuedEmailServiceTests).Assembly;
            var pdfStream = asm.GetManifestResourceStream("{0}.Messages.Attachment.pdf".FormatInvariant(asm.GetName().Name));
            var pdfBinary = pdfStream.ToByteArray();
            pdfStream.Seek(0, SeekOrigin.Begin);
            var path1 = "~/Attachment.pdf";
            var path2 = CommonHelper.MapPath(path1, false);
            ClassicAssert.IsTrue(pdfStream.ToFile(path2));

            var attachBlob = new QueuedEmailAttachment
            {
                StorageLocation = EmailAttachmentStorageLocation.Blob,
                MediaStorage = new MediaStorage { Id = 1, Data = pdfBinary },
                MediaStorageId = 1,
                Name = "blob.pdf",
                MimeType = "application/pdf"
            };
            var attachPath1 = new QueuedEmailAttachment
            {
                StorageLocation = EmailAttachmentStorageLocation.Path,
                Path = path1,
                Name = "path1.pdf",
                MimeType = "application/pdf"
            };
            var attachPath2 = new QueuedEmailAttachment
            {
                StorageLocation = EmailAttachmentStorageLocation.Path,
                Path = path2,
                Name = "path2.pdf",
                MimeType = "application/pdf"
            };

            var fileReferenceFile = new MediaFile
            {
                MimeType = "application/pdf",
                MediaStorage = new MediaStorage { Id = 2, Data = pdfBinary },
                MediaStorageId = 2,
                Extension = ".pdf",
                Name = "file.pdf"
            };
            var attachFile = new QueuedEmailAttachment
            {
                StorageLocation = EmailAttachmentStorageLocation.FileReference,
                Name = "file.pdf",
                MimeType = "application/pdf",
                MediaFile = fileReferenceFile
            };

            qe.Attachments.Add(attachBlob);
            qe.Attachments.Add(attachFile);
            qe.Attachments.Add(attachPath1);
            qe.Attachments.Add(attachPath2);

            Mock.Get(_mediaService).Setup(x => x.ConvertMediaFile(fileReferenceFile)).Returns(
                new MediaFileInfo(fileReferenceFile, _mediaStorageProvider.Value, null, null));

            var msg = _queuedEmailService.ConvertEmail(qe);

            ClassicAssert.IsNotNull(msg);
            ClassicAssert.IsNotNull(msg.To);
            ClassicAssert.IsNotNull(msg.From);

            ClassicAssert.AreEqual(msg.ReplyTo.Count, 1);

            var replyToAddress = new EmailAddress("replyto@mail.com", "ReplyToName");
            ClassicAssert.AreEqual(replyToAddress.ToString(), msg.ReplyTo.First().ToString());

            ClassicAssert.AreEqual(msg.Cc.Count, 2);
            ClassicAssert.AreEqual(msg.Cc.First().Address, "cc1@mail.com");
            ClassicAssert.AreEqual(msg.Cc.ElementAt(1).Address, "cc2@mail.com");

            ClassicAssert.AreEqual(msg.Bcc.Count, 2);
            ClassicAssert.AreEqual(msg.Bcc.First().Address, "bcc1@mail.com");
            ClassicAssert.AreEqual(msg.Bcc.ElementAt(1).Address, "bcc2@mail.com");

            ClassicAssert.AreEqual(qe.Subject, msg.Subject);
            ClassicAssert.AreEqual(qe.Body, msg.Body);

            ClassicAssert.AreEqual(msg.Attachments.Count, 4);

            var attach1 = msg.Attachments.First();
            var attach2 = msg.Attachments.ElementAt(1);
            var attach3 = msg.Attachments.ElementAt(2);
            var attach4 = msg.Attachments.ElementAt(3);

            // test file names
            ClassicAssert.AreEqual(attach1.Name, "blob.pdf");
            ClassicAssert.AreEqual(attach2.Name, "file.pdf");
            ClassicAssert.AreEqual(attach3.Name, "path1.pdf");
            ClassicAssert.AreEqual(attach4.Name, "path2.pdf");

            // test file streams
            ClassicAssert.AreEqual(attach1.ContentStream.Length, pdfBinary.Length);
            ClassicAssert.AreEqual(attach2.ContentStream.Length, pdfBinary.Length);
            ClassicAssert.Greater(attach3.ContentStream.Length, 0);
            ClassicAssert.Greater(attach4.ContentStream.Length, 0);

            // cleanup
            msg.Attachments.Each(x => x.Dispose());
            msg.Attachments.Clear();

            // delete attachment file
            File.Delete(path2);
        }

    }
}