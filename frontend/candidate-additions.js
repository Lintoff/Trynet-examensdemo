
(function (root) {
  "use strict";
  function norm(value) { return String(value || "").replace(/\s+/g, " ").trim().toLocaleLowerCase("sv"); }
  function workKey(w) { return [norm(w.title), norm(w.company), w.fromYear || "", w.fromMonth || ""].join("|"); }
  function merge(base, suggestions, terms) {
    var result = Object.assign({}, base, {
      termIds: (base.termIds || []).slice(), newTerms: (base.newTerms || []).map(function (p) { return Object.assign({}, p); }),
      workExperiences: (base.workExperiences || []).slice(), educations: (base.educations || []).slice(),
      certificates: (base.certificates || []).slice(), description: base.description || ""
    });
    var added = 0;
    suggestions.forEach(function (s) {
      if (s.kind === "competence") {
        var found = terms.find(function (t) {
          return t.id === s.termId || norm(t.name) === norm(s.value) || (t.synonyms || []).some(function (a) { return norm(a.name) === norm(s.value); });
        });
        if (s.termId && !found) throw new Error("Kompetenslistan har ändrats. Läs in den igen innan förslagen läggs till.");
        if (found) {
          if (result.termIds.indexOf(found.id) < 0) { result.termIds.push(found.id); added++; }
        } else if (norm(s.value) && !result.newTerms.some(function (p) { return norm(p.name) === norm(s.value); })) {
          result.newTerms.push({ name: s.value }); added++;
        }
      } else if (s.kind === "work" && s.work && !result.workExperiences.some(function (w) { return workKey(w) === workKey(s.work); })) {
        result.workExperiences.push(Object.assign({}, s.work)); added++;
      } else if (s.kind === "education" || s.kind === "certificate") {
        var list = s.kind === "education" ? result.educations : result.certificates;
        if (norm(s.value) && !list.some(function (v) { return norm(v) === norm(s.value); })) { list.push(s.value); added++; }
      } else if (s.kind === "text" && norm(s.value) && norm(result.description).indexOf(norm(s.value)) < 0) {
        result.description += (result.description ? "\n\n" : "") + s.value; added++;
      }
    });
    if (result.description.length > 4000) throw new Error("Tilläggen får inte plats i fritextfältet (högst 4 000 tecken). Välj färre texttillägg. Ingenting har ändrats.");
    if ([result.workExperiences, result.educations, result.certificates].some(function (list) { return list.length > 50; }))
      throw new Error("Högst 50 rader per lista. Välj färre tillägg. Ingenting har ändrats.");
    return { profile: result, added: added };
  }
  if (typeof module !== "undefined" && module.exports) module.exports = { merge: merge };
  else root.CandidateAdditions = { merge: merge };
})(typeof window === "undefined" ? this : window);
