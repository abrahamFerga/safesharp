#![allow(unused, non_snake_case)]
struct Person { Age: i32 }
struct Holder<T> { value: T }
impl<T> Holder<T> {
    fn Give(&mut self) -> T {
        let given = self.value;
        given
    }
}
fn main() { std::process::exit(Holder { value: Box::new(Person { Age: 1 }) }.Give().Age); }
