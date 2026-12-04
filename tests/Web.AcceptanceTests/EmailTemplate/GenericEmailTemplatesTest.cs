using System.Net.Http.Json;
using System.Text;
using System.Net.Http.Headers;
using VibraHeka.Web.AcceptanceTests.Generic;
using VibraHeka.Web.EmailTemplates;
using static System.Net.HttpStatusCode;

namespace VibraHeka.Web.AcceptanceTests.EmailTemplate;

public class GenericEmailTemplatesTest : GenericAcceptanceTest<VibraHekaProgram>
{
    protected const string AdminEndpoint = "/api/v1/email-templates/admin";
    protected const string AdminContentEndpoint = "/api/v1/email-templates/admin/content";
    protected const string AdminAttachmentsEndpoint = "/api/v1/email-templates/admin/attachments";

    protected Task<HttpResponseMessage> InvokeGetTemplate() => 
        Client.GetAsync(AdminEndpoint);

    protected Task<HttpResponseMessage> InvokeCreateTemplate(CreateEmailTemplateRequest request) => 
        Client.PutAsJsonAsync(AdminEndpoint, request);
    
    protected Task<HttpResponseMessage> InvokeChangeTemplateName(UpdateEmailTemplateNameRequest request) => 
        Client.PatchAsJsonAsync(AdminEndpoint, request);

    protected Task<HttpResponseMessage> InvokeChangeTemplateNameRaw(UpdateEmailTemplateNameRequest request) =>
        Client.PatchAsJsonAsync(AdminEndpoint, request);
    
    protected Task<HttpResponseMessage> InvokeGetTemplateContent(string templateId) =>
        Client.GetAsync($"{AdminContentEndpoint}?templateId={Uri.EscapeDataString(templateId)}");

    protected Task<HttpResponseMessage> InvokeUpdateTemplateContent(
        string templateId,
        MultipartFormDataContent form) =>
        Client.PutAsync(
            $"{AdminContentEndpoint}?templateID={Uri.EscapeDataString(templateId)}",
            form);
    
    protected Task<HttpResponseMessage> InvokeAddAttachment(
        string templateId,
        string attachmentName,
        MultipartFormDataContent form) =>
        Client.PutAsync(
            $"{AdminAttachmentsEndpoint}?attachmentName={Uri.EscapeDataString(attachmentName)}&templateID={Uri.EscapeDataString(templateId)}",
            form);
    
    protected Task<GetTemplatesResponse> PerformGetTemplate() =>
        PerformCallAndRetrieveContent<GetTemplatesResponse>(InvokeGetTemplate);
    
    protected Task<CreateEmailTemplateResponse> PerformCreateTemplate(CreateEmailTemplateRequest request) =>
        PerformCallAndRetrieveContent<CreateEmailTemplateResponse>(() => InvokeCreateTemplate(request));
    
    protected Task<AddAttachmentResponse> PerformAddAttachment(
        string templateId,
        string attachmentName,
        MultipartFormDataContent form) =>
        PerformCallAndRetrieveContent<AddAttachmentResponse>(
            () => InvokeAddAttachment(templateId, attachmentName, form));
    
    protected Task<GetEmailTemplateContentResponse> PerformGetTemplateContent(string templateId) =>
        PerformCallAndRetrieveContent<GetEmailTemplateContentResponse>(() => InvokeGetTemplateContent(templateId));
    
    protected Task PerformChangeTemplateName(UpdateEmailTemplateNameRequest request) =>
        PerformCallAndExpectStatusCode(() => InvokeChangeTemplateName(request), NoContent);
    
    protected Task PerformUpdateTemplateContent(string templateId, MultipartFormDataContent form) =>
        PerformCallAndExpectStatusCode(() => InvokeUpdateTemplateContent(templateId, form), NoContent);
    
    protected static MultipartFormDataContent BuildAddAttachmentForm(string templateId, string attachmentName,
        string fileName, string contentType, byte[]? fileBytes = null)
    {
        MultipartFormDataContent form = new();
        StringContent templateIdContent = new(templateId, Encoding.UTF8);
        StringContent attachmentNameContent = new(attachmentName, Encoding.UTF8);
        form.Add(templateIdContent, "templateID");
        form.Add(attachmentNameContent, "attachmentName");

        if (fileBytes != null)
        {
            StreamContent filePart = new(new MemoryStream(fileBytes));
            filePart.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(filePart, "file", fileName);
        }

        return form;
    }
    
    protected static MultipartFormDataContent BuildChangeTemplateContentFormData(string templateId, byte[]? fileBytes = null,
        string fileName = "template.html", string contentType = "text/html")
    {
        MultipartFormDataContent form = new();
        form.Add(new StringContent(templateId), "templateID");

        if (fileBytes != null)
        {
            StreamContent filePart = new(new MemoryStream(fileBytes));
            filePart.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            form.Add(filePart, "templateFile", fileName);
        }

        return form;
    }
    
    protected static byte[] BuildPngBytes()
    {
        return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];
    }

    protected static byte[] BuildMp4Bytes()
    {
        return [0x00, 0x00, 0x00, 0x18, 0x66, 0x74, 0x79, 0x70, 0x6D, 0x70, 0x34, 0x32];
    }
}
