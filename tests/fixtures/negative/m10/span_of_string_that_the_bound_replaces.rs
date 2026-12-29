#![allow(unused, non_snake_case)]
struct Names { name: String, count: usize }
impl Names {
    fn count(&mut self) -> usize { self.name = String::from("other"); self.count += 1; self.count }
    fn next(&mut self) -> &str { let old = self.name.clone(); let n = self.count(); &old[n..] }
}
fn run() -> i32 {
    let mut names = Names { name: String::from("first"), count: 0 };
    names.next().len() as i32
}
fn main() { std::process::exit(run()); }
