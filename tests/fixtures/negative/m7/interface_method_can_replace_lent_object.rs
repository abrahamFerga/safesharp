#![allow(unused, non_snake_case)]
struct Name { Length: i32 }
struct Person { Name: Box<Name> }
trait IUser { fn Use(&mut self, person: &mut Box<Person>); }
fn Use<T: IUser>(user: &mut T, mut person: Box<Person>) -> i32 { let name = &person.Name; user.Use(&mut person); name.Length }
fn main() {}
